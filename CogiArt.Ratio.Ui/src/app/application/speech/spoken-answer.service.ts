// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads Ratio's answer aloud in the one window that holds the send gesture and the microphone (the input bar, or the main page in a
 * plain browser); provided by that page. prepare must be called synchronously in the send handler (the audio of the browser opens
 * only there) and follow takes the run the send started: its state is read every second until it ends; in the conversation mode
 * every 300 ms first, for at most 10 s, while the run works and no read has failed. When a confirmation waits, its
 * fixed announcement is said once per card; when it is answered, the answer is said once. Nothing else is ever spoken: no run that
 * was not sent here, no restored or reloaded run. The first utterance goes through the audio opened by the send; a later one (after a
 * decision made in another window) is read only if the browser allows audio without a click, else it stays text. silence stops the
 * voice and drops the run: a new send, a recording (here or in another window), sign-out and a new conversation. leave stops the voice
 * too but follows the run on, only to mark its later warnings: the page left the conversation, a closed panel, another window starting
 * to speak and, inside the client shell, a hidden window or a folded bar. Those
 * reads run in the background and do not count as use. refused does the same for a run the refused request interrupted. Nothing is said while a
 * recording of this window is not idle (also while its words are still recognised) or another window records; what would have been
 * said then is dropped. A card settled elsewhere stops only its own announcement, never an answer. While an official warning is
 * read, or is about to be, the next words are said after it instead of replacing it; a stop drops them all. An announcement added this way
 * is said to its end even when its card is settled meanwhile, and the answer comes after it. A warning counts as said only when it was
 * played to its end: one that was not is read again with the later words and marked (UnheardWarningsService), unless the person
 * ended the voice. Who ended it is said where it happens (silenceByPerson, stoppedByPerson); an end nobody claims marks. This service never decides a
 * confirmation. owed is true from the send until the answer was handed to the voice (also while a card waits, and while a reading
 * without a click is still starting); the spoken conversation keeps the microphone closed meanwhile. After conversationBegins the
 * voice was stopped by the mode, so the next utterance is read without the audio of the send.
 * @param runId - The id of the run the send of this window started
 */
import { DOCUMENT } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { KcShellBridgeService, KcShellHostService, KcShellMessageType } from '@cogiart/common/core';
import { SpeechOutputController } from '@cogiart/common/speech';
import { TranslateService } from '@ngx-translate/core';
import { defer, exhaustMap, filter, interval, merge, retry, Subscription, takeWhile, tap, throwError, timer } from 'rxjs';
import {
  AWAITING_CONFIRMATION,
  HTTP_NOT_FOUND,
  POLL_INTERVAL_MS,
  POLL_RETRIES,
  POLL_TALK_INTERVAL_MS,
  POLL_TALK_LIMIT_MS,
  WORKING,
} from '../../domain/constants/run.constants';
import { SPOKEN_ANSWER_READ_KEY } from '../../domain/constants/voice.constants';
import { endsWithWords, spokenAnswer, spokenCards, spokenWarnings, Translate, unsaidWarningLines, warningLineId } from '../../domain/helpers/spoken-words.helper';
import { CallLine } from '../../domain/models/runs/call-line.interface';
import { PendingConfirmation } from '../../domain/models/runs/pending-confirmation.interface';
import { RunView } from '../../domain/models/runs/run-view.interface';
import { PageShowService } from '../shell/page-show.service';
import { ConversationChannelService } from '../panel/conversation-channel.service';
import { RunsService } from '../runs/runs.service';
import { OtherRecordingsService } from './other-recordings.service';
import { UnheardWarningsService } from './unheard-warnings.service';
import { VoiceAnnouncementService } from './voice-announcement.service';

const VISIBILITY_EVENT = 'visibilitychange';
const HIDDEN_STATE: DocumentVisibilityState = 'hidden';

@Injectable()
export class SpokenAnswerService {
  private readonly output = inject(SpeechOutputController);
  private readonly runs = inject(RunsService);
  private readonly channel = inject(ConversationChannelService);
  private readonly translator = inject(TranslateService);
  private readonly document = inject(DOCUMENT);
  private readonly otherRecordings = inject(OtherRecordingsService);
  private recordsHere: () => boolean = () => false;
  private talksHere: () => boolean = () => false;
  private readonly announced = new Set<string>();
  private readonly unheard = inject(UnheardWarningsService);
  /** The warnings lines that were played to their end. */
  private readonly saidWarnings = new Set<string>();
  /** Those handed to the voice whose end is not known yet. */
  private readonly warningsUnderway = new Set<string>();
  /** Who ended what is read now. */
  private ending = { byPerson: false };
  private readonly translate: Translate = (key, params) => this.translator.instant(key, params) as string;
  private following: Subscription | null = null;
  private followedId: string | null = null;
  /** The run that was still followed when the request now on its way was sent, with the warnings that are settled. */
  private interrupted: { readonly runId: string; readonly said: ReadonlySet<string> } | null = null;
  private armed = false;
  private primed = false;
  private announcing = false;
  /** The answer is no longer wanted aloud: leave was called since the send. */
  private away = false;
  /** The voice was given an official warning; what is said next must not cut it off. */
  private warning = false;
  private starting: Promise<unknown> | undefined;
  private quick = false;
  private generation = 0;
  private readonly owedValue = signal(false);
  /** The followed run whose answer is still to be read, for what must not cut the voice off. */
  private reading: { readonly runId: string; readonly done: Promise<void>; readonly finish: () => void } | null = null;
  readonly owed = this.owedValue.asReadonly();

  constructor() {
    inject(VoiceAnnouncementService);
    const hosted = inject(KcShellHostService).isHosted;
    const onVisibilityChange = (): void => {
      if (hosted() && this.document.visibilityState === HIDDEN_STATE) this.leave();
    };
    this.document.addEventListener(VISIBILITY_EVENT, onVisibilityChange);
    const releaseHold = inject(PageShowService).holdFor((runId) => (this.reading?.runId === runId && this.audible() ? this.reading.done : null));
    const leaveShell = inject(KcShellBridgeService).onMessage((message) => {
      if (message.type === KcShellMessageType.FOLDED) this.leave();
    });
    merge(this.channel.signedOut, this.channel.cleared, this.channel.recordingStarted)
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.silenceByPerson());
    merge(this.channel.closed, this.channel.speaking)
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.leave());
    this.channel.cardSettled.pipe(takeUntilDestroyed()).subscribe(() => {
      if (!this.announcing) return;
      this.announcing = false;
      this.output.stop();
    });
    inject(DestroyRef).onDestroy(() => {
      this.document.removeEventListener(VISIBILITY_EVENT, onVisibilityChange);
      leaveShell();
      releaseHold();
      this.unheard.watchRecording(() => false);
      this.silence();
    });
  }

  /** The composer of the page tells how to ask whether its recording is idle. */
  watchRecording(records: () => boolean): void {
    this.recordsHere = records;
    this.unheard.watchRecording(records);
  }

  /** The composer tells how to ask whether its spoken conversation runs. */
  watchConversation(talks: () => boolean): void {
    this.talksHere = talks;
  }

  prepare(): void {
    this.stoppedByPerson();
    const runId = this.following?.closed === false ? this.followedId : null;
    const interrupted = runId === null ? null : { runId, said: new Set([...this.saidWarnings, ...this.warningsUnderway]) };
    this.drop();
    this.interrupted = interrupted;
    this.output.prepare();
    this.armed = this.output.enabled();
    this.primed = this.armed;
    this.owedValue.set(this.armed);
    if (this.armed) this.output.refresh();
  }

  conversationBegins(): void {
    this.stoppedByPerson();
    this.primed = false;
  }

  /** The mode closed the audio when it ended, so the audio of the send is gone as well. */
  conversationEnds(): void {
    this.quick = false;
    this.primed = false;
  }

  follow(runId: string): void {
    if (!this.armed) return;
    this.following?.unsubscribe();
    this.followedId = runId;
    this.finishReading();
    let finish: () => void = () => undefined;
    const done = new Promise<void>((resolve) => (finish = resolve));
    this.reading = { runId, done, finish };
    this.quick = this.talksHere();
    const quickUntil = Date.now() + POLL_TALK_LIMIT_MS;
    const isQuick = (): boolean => this.quick && this.talksHere() && Date.now() < quickUntil;
    let extraRetryDelay = 0;
    this.following = defer(() =>
      merge(
        timer(POLL_INTERVAL_MS, POLL_INTERVAL_MS).pipe(filter(() => !isQuick())),
        interval(POLL_TALK_INTERVAL_MS).pipe(takeWhile(isQuick)),
      ),
    )
      .pipe(
        exhaustMap(() => {
          const startedQuick = isQuick();
          return this.runs.read(runId, 0, this.away).pipe(
            tap({
              error: () => {
                this.quick = false;
                extraRetryDelay = startedQuick ? POLL_INTERVAL_MS : 0;
              },
            }),
          );
        }),
        tap((run) => {
          if (run.status === AWAITING_CONFIRMATION) this.quick = false;
        }),
        retry({
          count: POLL_RETRIES,
          resetOnSuccess: true,
          delay: (error: unknown) =>
            error instanceof HttpErrorResponse && error.status === HTTP_NOT_FOUND
              ? throwError(() => error)
              : timer(POLL_INTERVAL_MS + extraRetryDelay),
        }),
        takeWhile((run) => run.status === WORKING || run.status === AWAITING_CONFIRMATION, true),
      )
      .subscribe({
        next: (run) => this.hear(run),
        // Once left, the voice may be reading something else by now.
        error: () => (this.away ? this.drop() : this.silence()),
      });
  }

  /** The person ended the voice: a stop, a new question, a new conversation. Every other end calls silence. */
  silenceByPerson(): void {
    this.stoppedByPerson();
    this.silence();
  }

  /** For a voice the library stops itself on a command of the person: called in the same step, it counts for what was read until now. */
  stoppedByPerson(): void {
    this.ending.byPerson = true;
    this.ending = { byPerson: false };
  }

  /** The request came to nothing. A run it interrupted is followed again, in silence, to mark its later warnings. */
  refused(): void {
    const interrupted = this.interrupted;
    this.silence();
    if (interrupted === null) return;
    this.away = true;
    this.armed = true;
    interrupted.said.forEach((id) => this.saidWarnings.add(id));
    this.follow(interrupted.runId);
  }

  silence(): void {
    this.drop();
    this.output.stop();
  }

  /** Nothing more is said until the next send, but the run is followed on, so a later warning is marked. */
  leave(): void {
    this.finishReading();
    this.away = true;
    // Cut off here they are marked once, by their end; another window may play them before the run is read again.
    this.warningsUnderway.forEach((id) => this.saidWarnings.add(id));
    this.primed = false;
    this.announcing = false;
    this.warning = false;
    this.owedValue.set(false);
    this.output.stop();
  }

  private finishReading(): void {
    this.reading?.finish();
  }

  private drop(): void {
    this.finishReading();
    this.away = false;
    this.interrupted = null;
    this.following?.unsubscribe();
    this.following = null;
    this.announced.clear();
    this.saidWarnings.clear();
    this.warningsUnderway.clear();
    this.armed = false;
    this.primed = false;
    this.announcing = false;
    this.warning = false;
    this.generation++;
    this.owedValue.set(false);
  }

  private hear(run: RunView): void {
    const cards = run.pending.filter((card) => !this.announced.has(card.id));
    if (cards.length > 0) {
      cards.forEach((card) => this.announced.add(card.id));
      this.sayCards(run, cards);
      this.settle(run);
      return;
    }

    const handed = endsWithWords(run) ? this.sayWarnings(run) : undefined;
    const answer = spokenAnswer(run, this.translate, this.language(), new Set((run.calls ?? []).map(warningLineId)));
    const said = answer === null ? handed : (this.say(answer, false) ?? handed);
    this.settle(run, said);
    if (run.status !== WORKING && run.status !== AWAITING_CONFIRMATION) this.finishWhenHeard(said);
  }

  private finishWhenHeard(handed: Promise<unknown> | undefined): void {
    const reading = this.reading;
    void Promise.resolve(handed)
      .then(() => this.output.whenHeard())
      .finally(() => reading?.finish());
  }

  /** The official warnings not said yet stand before the cards. Such words are not stopped when a card is settled. */
  private sayCards(run: RunView, cards: readonly PendingConfirmation[]): void {
    void this.sayWarnings(run);
    void this.say(spokenCards(cards, this.translate), true);
  }

  /** Handed over on their own, before the other words, so their end is known whatever becomes of the words after them. */
  private sayWarnings(run: RunView): Promise<unknown> | undefined {
    const lines = this.unsaid(run);
    if (lines.length === 0) return undefined;
    const ids = lines.map(warningLineId);
    if (!this.audible()) {
      if (this.output.enabled()) this.unheard.missed(run.id);
      // Marked once: another window may have played them by the next read, and here nothing is said any more.
      if (this.away) ids.forEach((id) => this.saidWarnings.add(id));
      return undefined;
    }
    const handed = this.say(spokenWarnings(lines, this.translate, this.language()).join(' '), false);
    this.warning = true;
    ids.forEach((id) => this.warningsUnderway.add(id));
    const generation = this.generation;
    const ending = this.ending;
    void this.output.whenHeard().then((heard) => {
      if (heard === 'played') this.unheard.played(run.id);
      if (generation === this.generation) {
        ids.forEach((id) => this.warningsUnderway.delete(id));
        if (heard === 'played') ids.forEach((id) => this.saidWarnings.add(id));
      }
      // A recording of this window stops the voice in the library, before anything here can say so.
      const endedByPerson = heard === 'stopped' && (ending.byPerson || this.recordsHere());
      if (heard !== 'played' && !endedByPerson) this.unheard.missed(run.id);
    });
    return handed;
  }

  /** Without what the button read or is reading; what is said next then follows that reading. */
  private unsaid(run: RunView): readonly CallLine[] {
    if (this.unheard.reading(run.id)) this.warning = true;
    return unsaidWarningLines(run, new Set([...this.saidWarnings, ...this.warningsUnderway, ...this.unheard.readByButton(run.id)]));
  }

  private language(): string {
    return this.translator.currentLang || navigator.language;
  }

  private audible(): boolean {
    return !this.away && this.output.enabled() && !this.recordsHere() && !this.otherRecordings.active();
  }

  /** Nothing is owed any more once the run is over (a run stopped with its card still listed included). */
  private settle(run: RunView, handed?: Promise<unknown>): void {
    if (run.status === WORKING || run.status === AWAITING_CONFIRMATION) return;

    const generation = this.generation;
    const settle = (): void => {
      if (generation === this.generation) this.owedValue.set(false);
    };
    if (handed === undefined) settle();
    else void handed.finally(settle);
  }

  /** The promise of a reading that is still starting; undefined when the words were handed to the voice at once or dropped. */
  private say(words: string, announcement: boolean): Promise<unknown> | undefined {
    if (!this.audible()) return undefined;
    if (this.warning && this.output.append(words)) return this.starting;
    this.warning = false;
    this.announcing = announcement;
    this.starting = undefined;
    if (!this.primed) return (this.starting = this.output.readAutomatically(SPOKEN_ANSWER_READ_KEY, words));

    this.primed = false;
    this.output.answer({ kind: 'begin' });
    this.output.answer({ kind: 'text', text: words });
    this.output.answer({ kind: 'end' });
    return undefined;
  }
}
