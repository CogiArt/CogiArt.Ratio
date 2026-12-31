// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The request composer of Ratio: CogiArt.Common's bar field with its dictation, the owner's open draft and the closed segments (pasted
 * blocks and the owner's words before them). What the owner types or dictates is speech; anything pasted, dropped or entered another way
 * becomes a marked, read-only block with a remove button (the kind comes from the input event, never from the text; an input the field
 * cannot classify counts as pasted). The owner's field is the bar field (the input event decides the origin of every run of text, Typed and
 * Dictated count as speech, Foreign as pasted: segmentKindOfOrigin); the composer turns a foreign text the field diverts into a pasted block
 * and a dictation announced by the bar into speech in the draft. On submit it emits the segments in order; the page that owns the
 * conversation sends them and calls clear() once the request was accepted. The composer owns the draft, so it keeps it while its page is only hidden.
 * A held Enter never submits: the library's field does that itself and, after the window gained the focus or a text was taken over
 * (receive), sends a plain Enter only on its release. The composer adds what the field cannot see: a repeating Enter on one of the
 * buttons in the bar is cancelled, so it never clicks.
 * A recording or talk that begins silences the voice and drops the spoken answer (SpokenAnswerService of the page); while Ratio reads
 * aloud a command stops it, and a quiet line says why a reply could not be spoken. Escape and a taken-over text silence it too. A send
 * emits also while a recording is not done; the page asks holdSendForRecording before it sends or hands the text to another app: while
 * a recording runs or is recognised nothing leaves, a running one is finished (never cancelled) so its words land in the field, and a
 * line asks to send again. A recording that is still starting (the permission is asked) has no words yet: it is dropped and the send
 * goes on. A send also ends the listening for a speech interruption at once (the library would keep it for a moment after the voice
 * stopped, long enough to start a recording behind the send). So nothing said is lost and the spoken answer never reaches an open microphone. The microphone is locked while a request
 * is on its way, because its accepted answer empties the field. Start and end of a recording are announced to the other
 * windows (ConversationChannelService).
 * The draft, the blocks, a request on its way or in work and a running recording are reported as lost by a reload (reportLostByReload),
 * so the reload after an update asks first. The page that loads a new version by itself waits for the request and the recording
 * (KcPageHoldService); it sees the text and the blocks on its own.
 * The hints (working, decide first, send held, voice and failure) stand below the field, so a narrow screen keeps the field wide; with
 * shellControls, whose window is one bar high, they stay one truncated line beside it.
 * With shellControls, while a closed block waits and nothing was typed, the block takes the space of the narrow field (its hint is the
 * field's title); typing or dictating restores the normal layout. There the pasted mark is a small symbol and the remove button a cross.
 * With a conversationHost the bar also carries the button «Gespräch» (the library's KcConversationController, which reaches the host
 * through ConversationHostRelayService), only where the app's own recognition is available and Ratio is in front. Before the first
 * start on a device a notice stands above the bar (with shellControls in its place, one bar high). While the mode is on a state word
 * stands with the hints, the other windows are told as of a recording, Escape and the stop button end voice and answer but fold and
 * close nothing, and a locked composer ends the mode. Why the mode did not start or ended is a line until the next send. A heard
 * sentence never passes through the field: draft and blocks stay as they are.
 * @param conversationHost - What the page gives the spoken conversation; null (the default) shows no button
 * @param conversationActive - Emits when the mode begins and ends
 * @param busy - True while a request or a cancel is on its way (locks the field and the remove buttons)
 * @param working - True while a run works in the background or a decision is on its way (locks the field and the send button)
 * @param waiting - True while a confirmation card waits (locks the field and the send button, shows the hint to decide first)
 * @param activityKey - The i18n key of the working indicator, or null while nothing works
 * @param errorKey - The i18n key of the last failure, or null
 * @param errorDetailKey - The i18n key of its long form, for the title and for screen readers, or null
 * @param locked - True while the composer is not in front of the owner (behind another frame, folded to the round button of the
 *   dock): the frame's microphone is locked, so the space bar talks nothing
 * @param submitted - Emits the segments of the request, in order, when the owner sends it and sending is allowed
 * @param stopRequested - Emits when the owner presses the stop button of the frame
 * @param shellControls - The frame's controls for the client shell (grip, fold, conversation toggle) are shown and Escape
 *   counts from the whole page, and the status beside the field is one truncated line with its text as title (the shell's window is
 *   one bar high), a closed block takes one row (its text truncated, the whole text as title), the number of the further rows
 *   stands beside the list and the field is one line that scrolls sideways with the caret; false (the main page and the plain browser) shows none of them
* @param docked - The composer is the content of the browser's bar dock: it shows grip and fold, but none of the other controls of the
 * client window. It cannot be folded while a request or a run is at work, a recording runs or Ratio reads aloud, so nothing runs
 * behind the round button
 * @param conversationShown - Whether the answer is shown, for the conversation toggle
 * @param moveStarted - The primary button went down on the grip
 * @param foldRequested - The fold command was used
 * @param escaped - Escape was pressed while no recording ran
 * @param conversationToggled - The conversation toggle was used
 * @param role - The role whose icon and colour the frame shows, with roleName its name (null: Ratio's own); with roleSwitchable the
 *   icon is a button that emits roleIconPressed
 * @param noticeKey - The i18n key of a hint the empty field shows as its placeholder, or null
 * @param errorParams - The values the text of errorKey names
 * @param composing - True between the start and the end of an input-method composition
 * @param draft - The owner's open words in the input
 * @param segments - The closed segments of the message being written (the open draft follows them as speech); the remove button of each
 * names its block by kind and its number among the blocks of that kind (with shellControls a newly added pasted block is scrolled into view), and the input points to the list with aria-describedby while it exists
 */
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { afterNextRender, ChangeDetectionStrategy, Component, DestroyRef, computed, effect, ElementRef, inject, Injector, input, output, signal, untracked, viewChild } from '@angular/core';
import {
  KcBarButton,
  KcBarCommand,
  KcBarComponent,
  KcBarContent,
  KcBarDictation,
  KcBarEscapeScope,
  KcBarFieldDirective,
  KcBarForeignInsertion,
  KcBarRole,
  KcBarRoleName,
  KcBarRun,
  KcBarStatus,
  kcBarTexts,
  KcHandOverSource,
  KcBarSubmission,
} from '@cogiart/common/bar';
import { KcPageHoldService, KcRefuseHeldKeyDirective } from '@cogiart/common/core';
import {
  ConversationHost,
  ConversationKeys,
  ConversationStates,
  KC_CONVERSATION_HOST,
  KcConversationController,
  SpeechInputController,
  SpeechOutputController,
  SpeechSettingsRevisionService,
} from '@cogiart/common/speech';
import { KcFrontService } from '@cogiart/common/frame/outside';
import { TranslateModule } from '@ngx-translate/core';
import {
  DICTATION_SEPARATOR,
  HOSTED_FIELD_ROWS,
  PAGE_FIELD_ROWS,
  PASTED,
  SEGMENT_MORE_ROWS_KEY,
  SEGMENT_REMOVE_PASTED_KEY,
  SEGMENT_REMOVE_SPEECH_KEY,
  SEND_HELD_KEY,
  TRAILING_WHITESPACE,
} from '../../../domain/constants/run.constants';
import { CONVERSATION_STATE_KEYS } from '../../../domain/constants/spoken-conversation.constants';
import { SPOKEN_KEYS } from '../../../domain/constants/voice.constants';
import { reportLostByReload } from '../../../application/shell/reload-on-chunk-error.helper';
import { SpokenAnswerService } from '../../../application/speech/spoken-answer.service';
import { ConversationChannelService } from '../../../application/panel/conversation-channel.service';
import { ConversationHostRelayService } from '../../../application/speech/conversation-host-relay.service';
import { ConversationNoticeService } from '../../../application/speech/conversation-notice.service';
import { ConversationPresenceService } from '../../../application/speech/conversation-presence.service';
import { ConversationControlComponent } from '../conversation-control/conversation-control.component';
import { ConversationNoticeComponent } from '../conversation-notice/conversation-notice.component';
import { hasContent, liveRunsBefore, messageSegments, withForeign } from '../../../domain/helpers/composer-segments.helper';
import { segmentKindOfOrigin } from '../../../domain/helpers/segment-kind-of-origin.helper';
import { RequestSegment } from '../../../domain/models/runs/request-segment.interface';

const isMicrophoneOpen = (phase: string): boolean => phase === 'starting' || phase === 'recording';

@Component({
  selector: 'ratio-request-composer',
  imports: [TranslateModule, KcBarComponent, KcBarFieldDirective, ConversationControlComponent, ConversationNoticeComponent],
  providers: [
    SpeechInputController,
    ConversationHostRelayService,
    { provide: KC_CONVERSATION_HOST, useExisting: ConversationHostRelayService },
    KcConversationController,
    ConversationPresenceService,
  ],
  templateUrl: './request-composer.component.html',
  styleUrl: './request-composer.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  hostDirectives: [KcRefuseHeldKeyDirective],
  host: { '[class.ratio-composer-docked]': 'docked()' },
})
export class RequestComposerComponent {
  private readonly chatInput = viewChild.required<ElementRef<HTMLTextAreaElement>>('chatInput');
  private readonly field = viewChild.required(KcBarFieldDirective);
  private readonly bar = viewChild.required(KcBarComponent);
  private readonly conversationControl = viewChild(ConversationControlComponent);
  private readonly injector = inject(Injector);

  readonly speech = inject(SpeechInputController);
  readonly voice = inject(SpeechOutputController);
  private readonly spokenAnswer = inject(SpokenAnswerService, { optional: true });
  private readonly channel = inject(ConversationChannelService);
  private readonly recorderId = crypto.randomUUID();
  private announcedPhase: string | null = null;
  private readonly text = kcBarTexts();
  private readonly relay = inject(ConversationHostRelayService);
  readonly conversation = inject(KcConversationController);
  private readonly presence = inject(ConversationPresenceService);
  private readonly conversationNotice = inject(ConversationNoticeService);
  private readonly front = inject(KcFrontService).front;
  readonly conversationHost = input<ConversationHost | null>(null);
  readonly conversationActive = output<boolean>();
  private readonly noticeAsked = signal(false);
  private readonly endingHidden = signal(false);
  private readonly ownEndingKey = signal<string | null>(null);
  private conversationWasActive = false;
  readonly busy = input(false);
  readonly working = input(false);
  readonly waiting = input(false);
  readonly activityKey = input<string | null>(null);
  readonly errorKey = input<string | null>(null);
  readonly errorDetailKey = input<string | null>(null);
  readonly submitted = output<RequestSegment[]>();
  readonly stopRequested = output<void>();
  readonly shellControls = input(false);
  readonly docked = input(false);
  readonly locked = input(false);
  readonly conversationShown = input(false);
  readonly moveStarted = output<void>();
  readonly foldRequested = output<void>();
  readonly escaped = output<void>();
  readonly conversationToggled = output<void>();
  readonly role = input<KcBarRoleName>(KcBarRole.CONDUCT);
  readonly roleName = input<string | null>(null);
  readonly roleSwitchable = input(false);
  readonly noticeKey = input<string | null>(null);
  readonly errorParams = input<Readonly<Record<string, string>>>({});
  readonly roleIconPressed = output<void>();
  readonly composing = signal(false);
  private readonly sendHeld = signal(false);

  readonly movable = computed(() => this.shellControls() || this.docked());
  readonly canFold = computed(() => this.shellControls() || (!this.busy() && !this.working() && this.speech.phase() === 'idle' && !this.voice.speaking()));
  readonly escapeScope = computed(() => (this.shellControls() ? KcBarEscapeScope.DOCUMENT : KcBarEscapeScope.BAR));
  readonly lineRows = HOSTED_FIELD_ROWS;
  readonly growRows = PAGE_FIELD_ROWS;

  readonly draft = signal('');
  readonly segments = signal<RequestSegment[]>([]);
  readonly hasText = computed(() => hasContent(this.segments(), this.draft()));
  readonly sendHeldKey = computed(() => (this.sendHeld() && this.hasText() ? SEND_HELD_KEY : null));
  readonly blockFirst = computed(() => this.shellControls() && this.segments().length > 0 && this.draft().length === 0);
  readonly canSend = computed(() => !this.busy() && !this.working() && !this.waiting() && this.hasText());
  readonly conversationOffered = computed(
    () => this.relay.connected() && (this.conversation.active() || (this.conversation.available() && this.front() && !this.locked())),
  );
  readonly noticeShown = computed(() => this.noticeAsked() && this.conversationOffered() && !this.conversation.active());
  readonly stateKey = computed(() => {
    const state = this.conversation.state();
    return state === ConversationStates.OFF ? null : CONVERSATION_STATE_KEYS[state];
  });
  /** Why the mode did not start or ended, until the next send or start. */
  readonly noteKey = computed(() => (this.endingHidden() ? null : (this.conversation.messageKey() ?? this.ownEndingKey())));
  /**
   * What a screen reader is told of the mode. The visible lines are silent, and nothing is said while the microphone listens to the
   * owner, so the screen reader is not heard as a request.
   */
  readonly announcedKey = computed(() => {
    const state = this.conversation.state();
    const hears = state === ConversationStates.LISTENING || state === ConversationStates.UNDERSTANDING;
    return this.noteKey() ?? (hears ? null : this.stateKey());
  });
  readonly hearing = computed(
    () => this.conversation.state() === ConversationStates.LISTENING || this.conversation.state() === ConversationStates.UNDERSTANDING,
  );
  readonly stoppable = computed(() => this.working() || this.waiting() || (this.conversation.active() && this.relay.busy()));
  /** What stands beside the field, as the bar takes it: plain data in the language of the page. */
  readonly content = computed<KcBarContent>(() => ({
    status: this.statusLines(),
    ...this.blocks(),
    buttons: this.buttons(),
    field: { placeholder: this.blockFirst() ? '' : this.text()(this.noticeKey() ?? 'ratio.chat.placeholder') },
  }));

  constructor() {
    const speechSettings = inject(SpeechSettingsRevisionService);
    const atWork = (): boolean => this.busy() || this.working() || this.speech.phase() !== 'idle' || this.conversation.active();
    reportLostByReload(() => this.hasText() || atWork());
    inject(DestroyRef).onDestroy(inject(KcPageHoldService).hold(atWork));
    this.channel.recordingStarted.pipe(takeUntilDestroyed()).subscribe(() => this.endForOtherWindow());
    effect(() => {
      const host = this.conversationHost();
      untracked(() => this.relay.connect(host));
    });
    effect(() => {
      const active = this.conversation.active();
      untracked(() => this.conversationChanged(active));
    });
    effect(() => {
      if (this.locked() && this.conversation.active()) untracked(() => this.endForLock());
    });
    effect(() => {
      speechSettings.revision();
      untracked(() => this.speech.refresh());
    });
    effect(() => {
      if (this.speech.status() !== null) untracked(() => this.voice.refresh());
    });
    this.spokenAnswer?.watchRecording(() => this.speech.phase() !== 'idle');
    this.spokenAnswer?.watchConversation(this.conversation.active);
    effect(() => {
      const phase = this.speech.phase();
      untracked(() => {
        if (phase !== 'idle') this.silenceVoice();
        this.announceRecording(isMicrophoneOpen(phase) ? phase : null);
      });
    });
    inject(DestroyRef).onDestroy(() => this.announceRecording(null));
  }

  toggleConversation(): void {
    if (this.conversation.active()) {
      this.conversation.end();
      this.spokenAnswer?.stoppedByPerson();
    } else if (this.noticeAsked()) this.noticeAsked.set(false);
    else if (!this.conversationNotice.read()) this.noticeAsked.set(true);
    else this.beginConversation();
  }

  acceptNotice(): void {
    this.conversationNotice.markRead();
    this.beginConversation();
    this.focusConversationButton();
  }

  leaveNotice(): void {
    this.dismissNotice();
    this.focusConversationButton();
  }

  dismissNotice(): void {
    this.noticeAsked.set(false);
  }

  endConversation(): void {
    this.dismissNotice();
    this.conversation.end();
  }

  stop(): void {
    if (!this.conversation.active()) {
      this.stopRequested.emit();
      return;
    }

    const answering = this.relay.busy();
    this.stopConversationAnswer();
    if (this.waiting() || !answering) this.stopRequested.emit();
  }

  /** The library cannot see a folded dock and end() says nothing, so the composer says it like every other leaving. */
  private endForLock(): void {
    this.ownEndingKey.set(ConversationKeys.ENDED_AWAY);
    this.conversation.end();
  }

  /**
   * Another window of this browser records or began a conversation of its own: the later one wins. The host is
   * taken away for the end, so a running answer is not cancelled by it.
   */
  private endForOtherWindow(): void {
    if (!this.conversation.active()) return;
    this.ownEndingKey.set(ConversationKeys.ENDED_TAKEN);
    this.relay.connect(null);
    this.conversation.end();
    this.relay.connect(this.conversationHost());
  }

  /** Must stay inside the owner's click: the library opens the audio there. */
  private beginConversation(): void {
    this.noticeAsked.set(false);
    this.endingHidden.set(false);
    this.ownEndingKey.set(null);
    if (this.conversation.start()) this.spokenAnswer?.conversationBegins();
  }

  /** The notice took the focus with it, so it goes back to the button once the bar is drawn again. */
  private focusConversationButton(): void {
    afterNextRender(() => this.conversationControl()?.focus(), { injector: this.injector });
  }

  private conversationChanged(active: boolean): void {
    this.presence.show(active);
    if (active === this.conversationWasActive) return;
    this.conversationWasActive = active;
    if (!active) this.spokenAnswer?.conversationEnds();
    this.conversationActive.emit(active);
  }

  /** Only on a command of the person or when their recording begins. */
  silenceVoice(): void {
    if (this.spokenAnswer) this.spokenAnswer.silenceByPerson();
    else this.voice.stop();
  }

  private announceRecording(phase: string | null): void {
    if (phase === this.announcedPhase) return;
    this.announcedPhase = phase;
    if (phase === null) this.channel.announceRecordingEnded(this.recorderId);
    else this.channel.announceRecordingStarted(this.recorderId);
  }

  private statusLines(): KcBarStatus[] {
    const text = this.text();
    const inLine = this.shellControls();
    const place = inLine ? 'line' : 'below';
    const line = (key: string, id: string, kind: KcBarStatus['kind'], shown: string, extra: Partial<KcBarStatus> = {}): KcBarStatus => ({ key, id, kind, place, text: shown, ...extra });
    const titled = (shown: string) => (inLine ? shown : undefined);
    const lines: KcBarStatus[] = [];
    const state = this.conversation.state();
    const talking = state !== ConversationStates.OFF;
    if (!inLine) {
      const stateKey = this.stateKey();
      const noteKey = this.noteKey();
      if (stateKey) lines.push(line('conversation', 'ratio-chat-conversation-state', 'hint', text(stateKey), { quiet: true }));
      if (noteKey) lines.push(line('conversation-note', 'ratio-chat-conversation-note', 'hint', text(noteKey), { quiet: true }));
    }
    const activity = talking ? null : this.activityKey();
    if (activity) lines.push(line('working', 'ratio-chat-working', 'busy', text(activity), { title: titled(text(activity)) }));
    if (this.waiting() && !(talking && inLine)) lines.push(line('waiting', 'ratio-chat-decide-first', 'hint', text('ratio.chat.decide-first'), { quiet: true }));
    const held = this.sendHeldKey();
    if (held) lines.push(line('held', 'ratio-chat-send-held', 'hint', text(held), { title: titled(text(held)) }));
    const error = this.errorKey();
    const voiceFailure = this.voice.failureKey();
    if (!error && !held && voiceFailure) lines.push(line('voice', 'ratio-chat-voice-hint', 'hint', text(voiceFailure), { title: titled(text(voiceFailure)) }));
    if (error) {
      const detailKey = this.errorDetailKey();
      const detail = detailKey ? text(detailKey, this.errorParams()) : undefined;
      lines.push(line('error', 'ratio-chat-error', 'error', text(error, this.errorParams()), { detail, title: titled(detail ?? text(error, this.errorParams())) }));
    }
    return lines;
  }

  private blocks(): Pick<KcBarContent, 'items' | 'itemsId' | 'itemsLayout' | 'itemsWide' | 'itemsMore'> {
    const text = this.text();
    const segments = this.segments();
    const inLine = this.shellControls();
    return {
      itemsId: 'ratio-chat-segments',
      itemsLayout: inLine ? 'line' : 'stack',
      itemsWide: this.blockFirst(),
      itemsMore: inLine && segments.length > 1 ? text(SEGMENT_MORE_ROWS_KEY, { n: segments.length - 1 }) : undefined,
      items: segments.map((segment, index) => ({
        key: String(index),
        kind: segment.kind === PASTED ? 'pasted' : 'speech',
        text: segment.text,
        label: segment.kind === PASTED ? text('ratio.chat.pasted-label') : undefined,
        remove: { label: text(this.removeLabelKey(segment), { n: this.ordinal(index) }), text: text('ratio.chat.segment-remove'), disabled: this.busy() },
      })),
    };
  }

  private buttons(): KcBarButton[] {
    const text = this.text();
    const buttons: KcBarButton[] = [];
    if (this.voice.speaking()) buttons.push({ key: 'silence', id: 'ratio-chat-voice-stop', icon: 'silence', label: text(SPOKEN_KEYS.stop), place: 'trailing', tone: 'attention' });
    return buttons;
  }

  run(command: KcBarCommand): void {
    if (command.kind === 'remove') this.removeSegment(Number(command.key));
    else if (command.key === 'silence') this.stopVoice();
  }

  private stopConversationAnswer(): void {
    this.conversation.stopAnswer();
    this.spokenAnswer?.stoppedByPerson();
  }

  private stopVoice(): void {
    if (this.conversation.active()) this.stopConversationAnswer();
    else this.silenceVoice();
  }

  /** While the mode is on, Escape belongs to it (the library ends voice and answer): the page folds and closes nothing. */
  onEscape(): void {
    if (this.conversation.active()) return;
    if (this.noticeShown()) {
      this.dismissNotice();
      return;
    }
    this.silenceVoice();
    this.escaped.emit();
  }

  send(submission: KcBarSubmission): void {
    if (!this.canSend()) {
      return;
    }

    const segments = messageSegments(this.segments(), submission.runs);
    if (segments.length === 0) {
      return;
    }

    this.sendHeld.set(false);
    if (!this.conversation.active()) this.endingHidden.set(true);
    this.submitted.emit(segments);
  }

  /** True while a recording has words on the way: the page must not send then. A start still waiting for the microphone is dropped. */
  holdSendForRecording(): boolean {
    if (this.speech.phase() === 'starting') this.speech.cancel();
    if (this.speech.phase() === 'idle') {
      this.closeInterruption();
      return false;
    }
    this.sendHeld.set(true);
    this.finishRecording();
    return true;
  }

  /**
   * Ends the listening for a speech interruption; a recording that runs, starts or is recognised stays. Ends it at once; the
   * library (since e34bc44) does the same for a locked microphone only one effect later.
   */
  private closeInterruption(): void {
    if (this.speech.phase() === 'idle') this.speech.cancel();
  }

  /** For a page the owner leaves: a running recording is finished so its words stay in the field, a starting one is dropped. */
  endRecording(): void {
    if (this.speech.phase() === 'starting') this.speech.cancel();
    this.finishRecording();
  }

  private finishRecording(): void {
    if (this.speech.phase() === 'recording') this.speech.toggle();
  }

  guessRuns(): readonly KcBarRun[] {
    return this.field().runs();
  }

  handOverSource(): KcHandOverSource {
    return this.bar();
  }

  length(): number {
    return this.segments().reduce((sum, segment) => sum + segment.text.length, this.draft().length);
  }

  /** Puts the closed segments of a text from elsewhere behind the owner's words. */
  receive(received: readonly RequestSegment[]): void {
    if (this.spokenAnswer) this.spokenAnswer.silence();
    else this.voice.stop();
    this.field().awaitEnterRelease();
    this.segments.update((segments) => [...messageSegments(segments, this.field().takeSubmission()), ...received]);
    this.draft.set('');
    this.showNewestBlock();
  }

  focus(): void {
    this.chatInput().nativeElement.focus();
  }

  clear(): void {
    this.sendHeld.set(false);
    this.segments.set([]);
    this.draft.set('');
  }

  typed(text: string): void {
    this.draft.set(text);
  }

  syncDraft(): void {
    const text = this.chatInput().nativeElement.value;
    if (text !== this.draft()) {
      this.draft.set(text);
    }
  }

  takeForeign(insertion: KcBarForeignInsertion): void {
    this.segments.update((segments) => withForeign(segments, insertion.beforeRuns, insertion.inserted));
    this.draft.set(insertion.after);
    this.showNewestBlock();
  }

  restored(text: string): void {
    this.draft.set(text);
  }

  dictated(dictation: KcBarDictation): void {
    if (dictation.text.trim().length === 0) {
      return;
    }

    const input = this.chatInput().nativeElement;
    const text = input.value;
    const start = input.selectionStart ?? text.length;
    const end = input.selectionEnd ?? text.length;
    if (segmentKindOfOrigin(dictation.origin) === PASTED) {
      const before = liveRunsBefore(this.field().runs(), text.slice(0, start));
      this.segments.update((segments) => withForeign(segments, before, dictation.text));
      this.draft.set(text.slice(end));
      this.showNewestBlock();
      return;
    }

    const before = text.slice(0, start);
    const separator = before.length > 0 && !TRAILING_WHITESPACE.test(before) ? DICTATION_SEPARATOR : '';
    const next = before + separator + dictation.text + text.slice(end);
    this.field().adopt(next, dictation.origin);
    this.draft.set(next);
  }

  removeLabelKey(segment: RequestSegment): string {
    return segment.kind === PASTED ? SEGMENT_REMOVE_PASTED_KEY : SEGMENT_REMOVE_SPEECH_KEY;
  }

  ordinal(index: number): number {
    const segments = this.segments();
    return segments.slice(0, index + 1).filter((segment) => segment.kind === segments[index].kind).length;
  }

  removeSegment(index: number): void {
    this.segments.update((segments) => segments.filter((_, position) => position !== index));
  }

  private showNewestBlock(): void {
    if (!this.shellControls()) {
      return;
    }

    this.bar().revealNewestItem();
  }
}
