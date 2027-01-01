// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The runs whose official warning was to be read aloud but was not heard, in every window that shows the conversation: the window that
 * reads the answer says so on the conversation channel (the run id only), and a run leaves again once its warning was played, in
 * whichever window. The button settles only the lines it read: when the run has got a further warning meanwhile, it stays marked. A
 * reading that was stopped changes nothing. toggle must be called synchronously in the click: it reads only the
 * warnings of the run, in the window of the click (the browser opens the audio only there), or stops that reading. It ends when another
 * window speaks or records or says that the conversation is new, the owner signed out or the panel was closed, and does not start while a microphone is open. A
 * window that has no voice of its own learns whether the voice is ready when it hears of the warning. A window opened later asks
 * the others once which runs are marked; when none of them is left, nothing is known any more. A cleared conversation and a sign-out
 * remove every mark.
 * @param runs - The ids of the runs with a warning that was not heard
 * @param readable - The voice is ready, so a click can read the warning
 * @param microphoneOpen - This window or another one records, so nothing may start to speak
 */
import { computed, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { SpeechOutputController, SpeechReadOptions } from '@cogiart/common/speech';
import { TranslateService } from '@ngx-translate/core';
import { merge } from 'rxjs';
import { UNHEARD_WARNING_READ_KEY } from '../../domain/constants/voice.constants';
import { spokenWarnings, unsaidWarningLines, warningLineId } from '../../domain/helpers/spoken-words.helper';
import { RunView } from '../../domain/models/runs/run-view.interface';
import { ConversationChannelService } from '../panel/conversation-channel.service';
import { OtherRecordingsService } from './other-recordings.service';
import { VoiceAnnouncementService } from './voice-announcement.service';

const NOTHING: ReadonlySet<string> = new Set();
const CLICKED: SpeechReadOptions = { needsSpokenReplies: false, endsWhenAnswerBegins: false };

@Injectable({ providedIn: 'root' })
export class UnheardWarningsService {
  private readonly output = inject(SpeechOutputController);
  private readonly channel = inject(ConversationChannelService);
  private readonly translator = inject(TranslateService);
  private readonly otherRecordings = inject(OtherRecordingsService);
  private readonly unheard = signal<ReadonlySet<string>>(new Set());
  private readonly buttonLines = new Map<string, ReadonlySet<string>>();
  /** The warnings lines of a run as this window last showed it. */
  private readonly shownLines = new Map<string, readonly string[]>();
  private readonly recordsHere = signal<() => boolean>(() => false);

  readonly runs = this.unheard.asReadonly();
  readonly readable = computed(() => this.output.status()?.ready === true);
  readonly microphoneOpen = computed(() => this.recordsHere()() || this.otherRecordings.active());

  constructor() {
    inject(VoiceAnnouncementService);
    this.channel.warningUnheard.pipe(takeUntilDestroyed()).subscribe((runId) => {
      if (this.unheard().has(runId)) return;
      this.mark(runId);
      this.output.refreshQuietly();
    });
    this.channel.warningPlayed.pipe(takeUntilDestroyed()).subscribe((runId) => {
      this.forget(runId);
      this.readElsewhere(runId);
    });
    merge(this.channel.speaking, this.channel.recordingStarted, this.channel.cleared, this.channel.signedOut, this.channel.closed)
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.stopReading());
    this.channel.emptied.pipe(takeUntilDestroyed()).subscribe(() => this.unheard.set(new Set()));
    this.channel.warningAsked.pipe(takeUntilDestroyed()).subscribe(() => this.unheard().forEach((runId) => this.channel.announceWarningUnheard(runId)));
    this.channel.askForWarnings();
  }

  /** While spoken replies are off, nobody expects the warning to be read. */
  shown(runId: string): boolean {
    return !this.output.muted() && this.unheard().has(runId);
  }

  reading(runId: string): boolean {
    return this.output.readingKey() === UNHEARD_WARNING_READ_KEY + runId;
  }

  /** The warnings lines of a run that the button of this window has played or is reading, with those another window played since. */
  readByButton(runId: string): ReadonlySet<string> {
    return this.buttonLines.get(runId) ?? NOTHING;
  }

  /** The window that records tells how to ask whether its recording is idle. */
  watchRecording(records: () => boolean): void {
    this.recordsHere.set(records);
  }

  missed(runId: string): void {
    if (this.unheard().has(runId)) return;
    this.mark(runId);
    this.channel.announceWarningUnheard(runId);
  }

  played(runId: string): void {
    if (!this.unheard().has(runId)) return;
    this.forget(runId);
    this.channel.announceWarningPlayed(runId);
  }

  /** @param current - The run as the conversation shows it, asked again when the reading ended */
  toggle(current: () => RunView): void {
    const run = current();
    if (this.reading(run.id)) {
      this.output.stop();
      return;
    }
    if (this.microphoneOpen()) return;
    const language = this.translator.currentLang || navigator.language;
    const lines = unsaidWarningLines(run, NOTHING);
    const before = this.readByButton(run.id);
    this.buttonLines.set(run.id, new Set([...before, ...lines.map(warningLineId)]));
    const words = spokenWarnings(lines, (key, params) => this.translator.instant(key, params) as string, language);
    this.output.read(UNHEARD_WARNING_READ_KEY + run.id, words.join(' '), CLICKED);
    void this.output.whenHeard().then((heard) => {
      if (heard !== 'played') this.buttonLines.set(run.id, before);
      else if (unsaidWarningLines(current(), this.readByButton(run.id)).length === 0) this.played(run.id);
    });
  }

  stopReading(): void {
    if (this.output.readingKey()?.startsWith(UNHEARD_WARNING_READ_KEY)) this.output.stop();
  }

  /** The window that reads the answers follows no run any more once the button of another one spoke, so a warning that comes later is marked. */
  noteLater(run: RunView): void {
    this.shownLines.set(run.id, unsaidWarningLines(run, NOTHING).map(warningLineId));
    const read = this.readByButton(run.id);
    if (read.size > 0 && unsaidWarningLines(run, read).length > 0) this.missed(run.id);
  }

  private readElsewhere(runId: string): void {
    const read = this.readByButton(runId);
    if (read.size > 0) this.buttonLines.set(runId, new Set([...read, ...(this.shownLines.get(runId) ?? [])]));
  }

  private mark(runId: string): void {
    this.unheard.update((runs) => (runs.has(runId) ? runs : new Set([...runs, runId])));
  }

  private forget(runId: string): void {
    this.unheard.update((runs) => (runs.has(runId) ? new Set([...runs].filter((id) => id !== runId)) : runs));
  }
}
