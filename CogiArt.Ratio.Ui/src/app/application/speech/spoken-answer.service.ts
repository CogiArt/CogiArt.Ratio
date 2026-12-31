// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads Ratio's answer aloud in the one window that holds the send gesture and the microphone (the input bar, or the main page in a
 * plain browser); provided by that page. prepare must be called synchronously in the send handler (the audio of the browser opens
 * only there) and follow takes the run the send started: its state is read every second until it ends; in the conversation mode
 * every 300 ms first, for at most 10 s, while the run works and no read has failed. When a confirmation waits, its
 * fixed announcement is said once per card; when it is answered, the answer is said once. Nothing else is ever spoken: no run that
 * was not sent here, no restored or reloaded run. The first utterance goes through the audio opened by the send; a later one (after a
 * decision made in another window) is read only if the browser allows audio without a click, else it stays text. silence stops the
 * voice and drops the run: a new send, a recording (here or in another window), leaving, sign-out, a new conversation, a closed
 * panel, another window starting to speak and, inside the client shell, a hidden window or a folded bar. Nothing is said while a
 * recording of this window is not idle (also while its words are still recognised) or another window records; what would have been
 * said then is dropped. A card settled elsewhere stops only its own announcement, never an answer. While an official warning is
 * read, or is about to be, the next words are said after it instead of replacing it; a stop drops them all. An announcement added this way
 * is said to its end even when its card is settled meanwhile, and the answer comes after it. This service never decides a
 * confirmation. owed is true from the send until the answer was handed to the voice (also while a card waits, and while a reading
 * without a click is still starting); the spoken conversation keeps the microphone closed meanwhile. After conversationBegins the
 * voice was stopped by the mode, so the next utterance is read without the audio of the send.
 * @param runId - The id of the run the send of this window started
 */
import { DOCUMENT } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, effect, inject, Injectable, signal, untracked } from '@angular/core';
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
import { spokenAnswer, spokenCards, spokenWarnings, Translate, unsaidWarningLines, warningLineId } from '../../domain/helpers/spoken-words.helper';
import { PendingConfirmation } from '../../domain/models/runs/pending-confirmation.interface';
import { RunView } from '../../domain/models/runs/run-view.interface';
import { ConversationChannelService } from '../panel/conversation-channel.service';
import { RunsService } from '../runs/runs.service';
import { OtherRecordingsService } from './other-recordings.service';

const VISIBILITY_EVENT = 'visibilitychange';
const PAGE_HIDE_EVENT = 'pagehide';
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
  private readonly saidWarnings = new Set<string>();
  private readonly translate: Translate = (key, params) => this.translator.instant(key, params) as string;
  private following: Subscription | null = null;
  private armed = false;
  private primed = false;
  private announcing = false;
  /** The voice was given an official warning; what is said next must not cut it off. */
  private warning = false;
  private starting: Promise<unknown> | undefined;
  private quick = false;
  private generation = 0;
  private readonly owedValue = signal(false);
  readonly owed = this.owedValue.asReadonly();

  constructor() {
    const destroyRef = inject(DestroyRef);
    const hosted = inject(KcShellHostService).isHosted;
    const onVisibilityChange = (): void => {
      if (hosted() && this.document.visibilityState === HIDDEN_STATE) this.silence();
    };
    this.document.addEventListener(VISIBILITY_EVENT, onVisibilityChange);
    const view = this.document.defaultView;
    // A window that is closed stops its voice without telling; the others would keep their microphone shut.
    const onPageHide = (): void => {
      if (this.output.speaking()) this.channel.announceSpeakingEnded();
    };
    view?.addEventListener(PAGE_HIDE_EVENT, onPageHide);
    const leaveShell = inject(KcShellBridgeService).onMessage((message) => {
      if (message.type === KcShellMessageType.FOLDED) this.silence();
    });
    merge(this.channel.signedOut, this.channel.cleared, this.channel.closed, this.channel.speaking, this.channel.recordingStarted)
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.silence());
    this.channel.cardSettled.pipe(takeUntilDestroyed()).subscribe(() => {
      if (!this.announcing) return;
      this.announcing = false;
      this.output.stop();
    });
    let spoke = false;
    effect(() => {
      const speaking = this.output.speaking();
      if (speaking && !spoke) untracked(() => this.channel.announceSpeaking());
      if (!speaking && spoke) untracked(() => this.channel.announceSpeakingEnded());
      spoke = speaking;
    });
    destroyRef.onDestroy(() => {
      this.document.removeEventListener(VISIBILITY_EVENT, onVisibilityChange);
      view?.removeEventListener(PAGE_HIDE_EVENT, onPageHide);
      leaveShell();
      this.silence();
      if (spoke) this.channel.announceSpeakingEnded();
    });
  }

  /** The composer of the page tells how to ask whether its recording is idle. */
  watchRecording(records: () => boolean): void {
    this.recordsHere = records;
  }

  /** The composer tells how to ask whether its spoken conversation runs. */
  watchConversation(talks: () => boolean): void {
    this.talksHere = talks;
  }

  prepare(): void {
    this.drop();
    this.output.prepare();
    this.armed = this.output.enabled();
    this.primed = this.armed;
    this.owedValue.set(this.armed);
    if (this.armed) this.output.refresh();
  }

  conversationBegins(): void {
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
          return this.runs.read(runId, 0).pipe(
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
        error: () => this.silence(),
      });
  }

  silence(): void {
    this.drop();
    this.output.stop();
  }

  private drop(): void {
    this.following?.unsubscribe();
    this.following = null;
    this.announced.clear();
    this.saidWarnings.clear();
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

    const answer = spokenAnswer(run, this.translate, this.language(), this.saidWarnings);
    this.settle(run, answer === null ? undefined : this.say(answer, false));
  }

  /**
   * The official warnings not said yet stand before the cards. Such words are not stopped when a card is settled, because they are not
   * said a second time.
   */
  private sayCards(run: RunView, cards: readonly PendingConfirmation[]): void {
    const lines = this.audible() ? unsaidWarningLines(run, this.saidWarnings) : [];
    lines.forEach((line) => this.saidWarnings.add(warningLineId(line)));
    const words = [...spokenWarnings(lines, this.translate, this.language()), spokenCards(cards, this.translate)];
    void this.say(words.join(' '), lines.length === 0);
    if (lines.length > 0) this.warning = true;
  }

  private language(): string {
    return this.translator.currentLang || navigator.language;
  }

  private audible(): boolean {
    return this.output.enabled() && !this.recordsHere() && !this.otherRecordings.active();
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
