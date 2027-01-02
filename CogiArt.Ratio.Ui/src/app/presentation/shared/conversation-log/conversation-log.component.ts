// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The conversation of the page's RunConversationService: the owner's and Ratio's messages run by run (pasted segments marked), a
 * confirmation card for every waiting call (app; in plain words what a known writing call does and passes on, with tool and exact
 * arguments under Details, else tool and exactly the stored arguments; a line naming the sources whose text it may contain; until when; Allow and Decline, enabled only while
 * the run waits and the conversation does not block them because cards just moved or are being read again, never focused by the page; a held Enter or Space does not press them), below a run's cards, for a draft Dictor wrote, exactly one of: inside the
 * client shell a button that switches to Dictor and shows the order (where the shell can, in the chat panel by its own marker), in a browser in the local mode a link to a
 * loopback Dictor, else the sentence to look in Dictor (also while the mode is unknown, after a refused jump and without an address);
 * for a note of Auditus the run read, a fixed sentence with the button or the link of the same ways (for several notes one sentence
 * for all, without their number, and a numbered button each), and nothing where there is none;
 * a change of which one is shown holds the card buttons.
 * Also that Dictor asked back, the lines about calls (where Ratio looked, what failed), the call notices (never with a retry button), why a run stopped and the run's memory part.
 * The line or collecting card for the conversation's further proposals shows only under the newest run that has it; after an answered, lapsed or refused card that run is read again.
 * On a card without plain words Allow rests, focusable and saying why, until its arguments are measured and nothing of them is hidden
 * or all was shown once; a click on a resting Allow does nothing. Decline never rests.
 * In a restricted session (opened with a recovery code) a card has no Allow, only Decline, and says so; a change of the restriction
 * holds the card buttons.
 * A message is drawn by the shared kc-chat-line (a person or Ratio's symbol, the speaker as hidden text); the runs carry no time per
 * message, so none is shown.
 * The log scrolls on its own; while the owner reads near the end, new content scrolls into view, but not below a card that was already shown and still waits (content must not move under the
 * owner's click). A waiting card is brought into view when it appears, when something put above it pushes it away while the owner follows the end, and when the log comes into sight (it was
 * hidden, had no size yet, or the window becomes visible again). Whatever moves a waiting card that way, and every new width or height of
 * the log, holds its buttons for a moment. Model text is shown by interpolation only. An answer of Ratio is shown with its Markdown formatting (kc-markdown: nothing in it
 * becomes a link, an image or markup); the owner's text and pasted segments stay as written. In an answer of Ratio a placeholder of
 * another app is shown as the name Ratio was given for it, else as a numbered word (readable-names.helper); the stored and spoken
 * text keeps the placeholder.
 * Under a warning that was not heard stands a quiet line that offers to read it; its coming and going holds the card buttons, and
 * the reading ends when its run leaves the log.
 * @param emptyKey - The i18n key of the text shown while there is no run
 * @param logId - Id of the log element; a second log on the same page gets its own
 */
import { DatePipe, DOCUMENT, NgTemplateOutlet } from '@angular/common';
import { afterNextRender, afterRenderEffect, ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, input, signal, untracked, viewChild, viewChildren } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faMicrophone } from '@fortawesome/free-solid-svg-icons';
import { Router } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { SessionStateService } from '@cogiart/common/auth';
import { KcBarRole, KcChatLineComponent } from '@cogiart/common/bar';
import { KcRefuseHeldKeyDirective, KcSessionRestrictionService, KcShellHostService, KcShellRoleNames } from '@cogiart/common/core';
import { KcItemJumpService } from '@cogiart/common/frame';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { KcMarkdownComponent } from '@cogiart/common/markdown';
import { MCP_CLIENT_CONFIRM_REASON_KEYS } from '@cogiart/common/mcp-client';
import {
  APPROVE_KEY,
  CONFIRMATION_TEMPLATE_KEYS,
  DECLINE_KEY,
  SEARCH_APPROVE_KEY,
  SEARCH_DECLINE_KEY,
  SEARCH_EARLIER_KEY,
  SEARCH_TEMPLATE,
  WARNINGS_TEMPLATE,
} from '../../../domain/constants/confirm.constants';
import { lineParams } from '../../../domain/helpers/official-warnings.helper';
import { WARNING_LINES, WARNINGS_FOUND, WARNINGS_FOUND_ONE_KEY } from '../../../domain/constants/warnings.constants';
import { uiLanguage } from '../ui-language.helper';
import { OfficialWarningsComponent } from '../official-warnings/official-warnings.component';
import { UnheardWarningComponent } from '../unheard-warning/unheard-warning.component';
import { UnheardWarningsService } from '../../../application/speech/unheard-warnings.service';
import { PageShowService } from '../../../application/shell/page-show.service';
import { SearchSource } from '../../../domain/models/runs/search-source.interface';
import {
  APPROVE,
  CALL_LINE_KEYS,
  WEB_ADDRESS_PATTERN,
  SUCCESSFUL_CALL_LINES,
  CALL_NOTICE_KEYS,
  UNKNOWN_JOB_KEY,
  CHAT_EMPTY_KEY,
  DECISION_TRACE_KEYS,
  DECLINE,
  DRAFT_AS_LINK,
  DRAFT_AS_SENTENCE,
  DRAFT_AS_SWITCH,
  DRAFT_LOOK_IN_DICTOR_KEY,
  DRAFT_KEYS,
  DRAFT_ASKED_BACK,
  DRAFT_LOOK_IN,
  DRAFT_READY,
  AUDITUS_NOTE_PAGE,
  NOTE_KEYS,
  EXPIRY_TIME_FORMAT,
  FOLLOW_END_THRESHOLD_PX,
  OUTCOME_UNKNOWN,
  OWNER_ROLE,
  PASTED,
  STOP_REASON_KEYS,
  STOPPED,
} from '../../../domain/constants/run.constants';
import { TOOL_NAME_KEYS, UNKNOWN_TOOL_NAME_KEY } from '../../../domain/constants/tool-names.constants';
import { PAGE_VISIBLE } from '../../../domain/constants/bar-page.constants';
import { PANEL_URL } from '../../../domain/constants/app-paths.constants';
import { CallLine } from '../../../domain/models/runs/call-line.interface';
import { CallNotice } from '../../../domain/models/runs/call-notice.interface';
import { DecisionTrace } from '../../../domain/models/runs/decision-trace.interface';
import { ReadNote } from '../../../domain/models/runs/read-note.interface';
import { DraftNote } from '../../../domain/models/runs/draft-note.interface';
import { PendingConfirmation } from '../../../domain/models/runs/pending-confirmation.interface';
import { RunView } from '../../../domain/models/runs/run-view.interface';
import { auditusNoteId, auditusNoteUrl, dictorOrderId, dictorOrderUrl, isLoopbackAddress, linkAddress } from '../../../domain/helpers/dictor-order-url.helper';
import { withoutAllowedButNotRun } from '../../../domain/helpers/said-at-the-answer.helper';
import { conversationNames, placeholderNumbers, shownText } from '../../../domain/helpers/readable-names.helper';
import { cardsMoved } from '../../../application/runs/card-positions.helper';
import { runsShowingCheckFailed } from '../../../application/runs/check-failed-line.helper';
import { HEARD_SEGMENT_MARK } from '../../../domain/constants/heard.constants';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { FrameItemJumpService } from '../../../application/shell/frame-item-jump.service';
import { AboutMeOfferComponent } from '../about-me-offer/about-me-offer.component';
import { CardSourcesComponent } from '../card-sources/card-sources.component';
import { ConfirmArgumentsComponent } from '../confirm-arguments/confirm-arguments.component';
import { ConfirmPlainComponent } from '../confirm-plain/confirm-plain.component';
import { RunMemoryComponent } from '../../workplace/main/run-memory/run-memory.component';

const FOREIGN_OUTWARD_REASON = 'ForeignContentOutward';

@Component({
  selector: 'ratio-conversation-log',
  imports: [TranslateModule, DatePipe, FaIconComponent, NgTemplateOutlet, ConfirmPlainComponent, RunMemoryComponent, KcRefuseHeldKeyDirective, CardSourcesComponent, ConfirmArgumentsComponent, KcMarkdownComponent, KcChatLineComponent, AboutMeOfferComponent, OfficialWarningsComponent, UnheardWarningComponent],
  templateUrl: './conversation-log.component.html',
  styleUrl: './conversation-log.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:visibilitychange)': 'onVisibilityChange()' },
})
export class ConversationLogComponent {
  private readonly chatLog = viewChild.required<ElementRef<HTMLElement>>('chatLog');
  private readonly argumentBoxes = viewChildren(ConfirmArgumentsComponent);
  private followEnd = true;
  private shownItems = 0;
  private shownCards: readonly string[] = [];
  private shownRuns: readonly RunView[] = [];
  readonly logWidth = signal(0);
  private width = 0;
  private height = 0;
  private readonly document = inject(DOCUMENT);

  readonly conversation = inject(RunConversationService);
  protected readonly pages = inject(PageShowService);
  readonly emptyKey = input(CHAT_EMPTY_KEY);
  readonly logId = input('ratio-chat-log');
  readonly appRole = KcBarRole.CONDUCT;
  readonly pasted = PASTED;
  readonly heardMark = HEARD_SEGMENT_MARK;
  readonly heardIcon = faMicrophone;
  readonly confirmReasonKeys = MCP_CLIENT_CONFIRM_REASON_KEYS;
  readonly ownerRole = OWNER_ROLE;
  readonly decline = DECLINE;
  readonly expiryFormat = EXPIRY_TIME_FORMAT;
  readonly outcomeUnknown = OUTCOME_UNKNOWN;
  readonly successful = SUCCESSFUL_CALL_LINES;
  readonly warningLines = WARNING_LINES;
  private readonly language = uiLanguage();
  readonly linkAddress = linkAddress;
  readonly noteKeys = NOTE_KEYS;
  private readonly hosted = inject(KcShellHostService).isHosted;
  private readonly jumps = this.hosted() ? inject(KcItemJumpService) : null;
  private readonly shellJumps = this.jumps?.offered() === true;
  private readonly frameJump = inject(FrameItemJumpService);
  private readonly session = inject(SessionStateService);
  readonly restricted = inject(KcSessionRestrictionService).restricted;
  private shownRestricted = this.restricted();
  private readonly refusedJumps = signal<ReadonlySet<string>>(new Set());
  private readonly unheardWarnings = inject(UnheardWarningsService);
  private shownHints = '';
  private readonly hints = computed(() => {
    const runs = this.conversation.runs().filter((run) => this.lastWarningLine(run) && this.unheardWarnings.shown(run.id));
    return runs.map((run) => `${run.id}:${this.unheardWarnings.readable()}`).join();
  });
  private shownDrafts: ReadonlyMap<string, string> = new Map();
  private readonly draftForms = computed(
    (): ReadonlyMap<string, string> =>
      new Map(
        this.conversation.runs().flatMap((run) => [
          ...(run.drafts ?? []).map((note, index) => [`${run.id}:${index}`, this.draftForm(note)] as const),
          ...(run.readNotes ?? []).map((note, index) => [`${run.id}:note:${index}`, this.noteForm(note)] as const),
        ]),
      ),
  );
  private readonly translate = inject(TranslateService);
  private readonly names = computed(() => conversationNames(this.conversation.runs()));
  private readonly placeholders = computed(() =>
    placeholderNumbers(this.conversation.runs().flatMap((run) => run.messages.map((message) => message.text))),
  );
  protected readonly checkFailedRunIds = computed(() => runsShowingCheckFailed(this.conversation.runs()));
  protected readonly doseRunId = computed(() => [...this.conversation.runs()].reverse().find((run) => run.memory.dose)?.id);
  private readonly outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  // A frame's chat window and the panel of the client cannot open a page of this app.
  protected readonly memoryLinkable = this.outside?.chat === undefined && !(this.hosted() && inject(Router).url.startsWith(PANEL_URL));
  private readonly itemCount = computed(() =>
    this.conversation.runs().reduce(
      (count, run) =>
        count +
        run.messages.length +
        run.pending.length +
        run.callNotices.length +
        (run.calls?.length ?? 0) +
        (run.drafts?.length ?? 0) +
        (run.readNotes?.length ?? 0) +
        (this.conversation.decisions()[run.id]?.length ?? 0) +
        run.memory.offered.length +
        run.memory.stored.length +
        (run.memory.doseCount ? 1 : 0) +
        (run.memory.correction ? 1 : 0) +
        (run.status === STOPPED ? 1 : 0),
      0,
    ) + (this.aboutMe() === null ? 0 : 1),
  );

  /** The conversation the offer for «About me» is for: the server says it has something, and nothing works or waits in it. */
  readonly aboutMe = computed(() => {
    const last = this.conversation.runs().at(-1);
    if (!last?.aboutMeOffered || this.conversation.working() || this.conversation.waiting()) return null;
    return last.conversationId ?? null;
  });

  protected recount(): void {
    const runId = this.doseRunId();
    if (runId) this.conversation.reloadMemory(runId);
  }

  protected refused(runId: string): void {
    this.conversation.reloadMemory(runId);
    if (runId !== this.doseRunId()) this.recount();
  }

  protected lapsed(runId: string): void {
    this.conversation.markLapsed(runId);
    this.recount();
  }

  constructor() {
    afterRenderEffect(() => {
      const runs = this.conversation.runs();
      const count = this.itemCount();
      const hinted = this.hints() !== this.shownHints;
      this.shownHints = this.hints();
      const grew = count > this.shownItems || hinted;
      this.stopReadingOfGone(runs);
      this.shownItems = count;
      const cards = runs.flatMap((run) => run.pending.map((pending) => pending.id));
      const appeared = cards.some((id) => !this.shownCards.includes(id));
      const aimed = cards.some((id) => this.shownCards.includes(id));
      const pushed = cards.length > 0 && (hinted || cardsMoved(this.shownRuns, runs));
      this.shownCards = cards;
      this.shownRuns = runs;
      const forms = this.draftForms();
      const swapped = [...forms].some(([note, form]) => this.shownDrafts.has(note) && this.shownDrafts.get(note) !== form);
      this.shownDrafts = forms;
      const restrictionChanged = this.restricted() !== this.shownRestricted;
      this.shownRestricted = this.restricted();
      if ((swapped || restrictionChanged || hinted) && this.conversation.waiting()) {
        this.conversation.holdCards();
      }
      if ((appeared && !aimed) || (pushed && this.followEnd)) {
        this.revealCard();
      } else if (grew && this.followEnd && !aimed) {
        this.scrollToEnd();
      }
    });
    const destroyRef = inject(DestroyRef);
    afterNextRender(() => this.watchSize(destroyRef));
    destroyRef.onDestroy(() => this.stopReadingOfGone([]));
  }

  shown(text: string): string {
    return shownText(text, this.names(), this.placeholders(), (key, params) => this.translate.instant(key, params), true);
  }

  onVisibilityChange(): void {
    if (this.document.visibilityState === PAGE_VISIBLE) {
      this.argumentBoxes().forEach((box) => box.measure());
      this.cameIntoSight();
    }
  }

  follow(): void {
    this.followEnd = true;
    this.shownCards = [];
  }

  onLogScroll(): void {
    const log = this.chatLog().nativeElement;
    this.followEnd = log.scrollHeight - log.scrollTop - log.clientHeight <= FOLLOW_END_THRESHOLD_PX;
  }

  allow(run: RunView, pending: PendingConfirmation): void {
    if (this.restricted()) {
      return;
    }

    const box = this.argumentBox(pending);
    const wasResting = this.resting(pending);
    box?.measure();

    if (!wasResting && !this.resting(pending)) {
      this.conversation.decide(run, pending, APPROVE);
    }
  }

  resting(pending: PendingConfirmation): boolean {
    return !pending.plain && this.argumentBox(pending)?.readable() !== true;
  }

  restingReason(pending: PendingConfirmation): string {
    return this.argumentBox(pending)?.cut() === true ? 'ratio.confirm.allow-resting' : 'ratio.confirm.allow-measuring';
  }

  private argumentBox(pending: PendingConfirmation): ConfirmArgumentsComponent | undefined {
    return this.argumentBoxes().find((box) => box.pendingId() === pending.id);
  }

  draftNoteKey(note: DraftNote): string | null {
    if (note.kind === DRAFT_LOOK_IN) {
      return DRAFT_LOOK_IN_DICTOR_KEY;
    }

    return this.draftOrder(note) === null && this.draftUrl(note) === null ? DRAFT_KEYS[note.kind].alone : null;
  }

  draftWords(note: DraftNote) {
    return DRAFT_KEYS[note.kind === DRAFT_ASKED_BACK ? DRAFT_ASKED_BACK : DRAFT_READY];
  }

  draftOrder(note: DraftNote): string | null {
    const goes = note.kind !== DRAFT_LOOK_IN && (this.shellJumps || this.frameJump.offered());
    const order = goes ? dictorOrderId(note.url) : null;
    return order === null || this.refusedJumps().has(order) ? null : order;
  }

  draftUrl(note: DraftNote): string | null {
    if (note.kind === DRAFT_LOOK_IN || this.hosted() || this.frameJump.offered() || this.session.state()?.serverMode !== false) {
      return null;
    }

    const url = dictorOrderUrl(note.url);
    return url !== null && isLoopbackAddress(url) ? url : null;
  }

  openInDictor(order: string): void {
    const gone = this.frameJump.offered() ? this.frameJump.open(order) : this.jumps?.jump(KcShellRoleNames.WRITE, order) === true;
    if (!gone) {
      this.refusedJumps.update((refused) => new Set(refused).add(order));
    }
  }

  /** The id a button leads to. */
  noteId(note: ReadNote): string | null {
    const goes = this.shellJumps || this.frameJump.offered();
    const id = goes ? auditusNoteId(note.url) : null;
    return id === null || this.refusedJumps().has(id) ? null : id;
  }

  noteUrl(note: ReadNote): string | null {
    if (this.hosted() || this.frameJump.offered() || this.session.state()?.serverMode !== false) {
      return null;
    }

    const url = auditusNoteUrl(note.url);
    return url !== null && isLoopbackAddress(url) ? url : null;
  }

  anyNoteWay(notes: readonly ReadNote[]): boolean {
    return notes.some((note) => this.noteId(note) !== null || this.noteUrl(note) !== null);
  }

  openInAuditus(id: string): void {
    const gone = this.frameJump.offered() ? this.frameJump.open(id, AUDITUS_NOTE_PAGE) : this.jumps?.jump(KcShellRoleNames.LISTEN, id) === true;
    if (!gone) {
      this.refusedJumps.update((refused) => new Set(refused).add(id));
    }
  }

  private noteForm(note: ReadNote): string {
    if (this.noteId(note) !== null) {
      return DRAFT_AS_SWITCH;
    }

    return this.noteUrl(note) === null ? DRAFT_AS_SENTENCE : DRAFT_AS_LINK;
  }

  private draftForm(note: DraftNote): string {
    if (this.draftOrder(note) !== null) {
      return DRAFT_AS_SWITCH;
    }

    return this.draftUrl(note) === null ? DRAFT_AS_SENTENCE : DRAFT_AS_LINK;
  }

  /** The lines after a message; a kind this version of the page does not know has no sentence and is left out. */
  linesAt(run: RunView, position: number): readonly CallLine[] {
    return (run.calls ?? []).filter((line) => line.afterMessage === position && Object.hasOwn(CALL_LINE_KEYS, line.kind));
  }

  lastWarningLine(run: RunView): CallLine | undefined {
    return run.calls?.filter((line) => WARNING_LINES.has(line.kind)).at(-1);
  }

  callLineKey(line: CallLine): string {
    return line.kind === WARNINGS_FOUND && line.warnings?.warnings.length === 1 ? WARNINGS_FOUND_ONE_KEY : CALL_LINE_KEYS[line.kind];
  }

  callLineParams(line: CallLine): Readonly<Record<string, string>> {
    return lineParams(line, this.language());
  }

  approveKey(pending: PendingConfirmation): string {
    return this.asksAQuestion(pending) ? SEARCH_APPROVE_KEY : APPROVE_KEY;
  }

  declineKey(pending: PendingConfirmation): string {
    return this.asksAQuestion(pending) ? SEARCH_DECLINE_KEY : DECLINE_KEY;
  }

  earlierKey(pending: PendingConfirmation): string {
    if (pending.plain?.template === SEARCH_TEMPLATE) {
      return SEARCH_EARLIER_KEY;
    }

    return pending.plain ? 'ratio.confirm.earlier-may-have-run-plain' : 'ratio.confirm.earlier-may-have-run';
  }

  sourcesOf(line: CallLine): readonly SearchSource[] {
    return (line.sources ?? []).filter((source) => WEB_ADDRESS_PATTERN.test(source.address));
  }

  confirmTitleKey(pending: PendingConfirmation): string {
    if (pending.plain && this.asksAQuestion(pending)) {
      return CONFIRMATION_TEMPLATE_KEYS[pending.plain.template].what;
    }

    if (pending.reads) {
      return 'ratio.confirm.title-read';
    }

    return pending.plain ? 'ratio.confirm.title-plain' : 'ratio.confirm.title';
  }

  isSearch(pending: PendingConfirmation): boolean {
    return pending.plain?.template === SEARCH_TEMPLATE;
  }

  /** Nothing of a reading of the warnings is passed on, so its card names no sources. */
  isWarnings(pending: PendingConfirmation): boolean {
    return pending.plain?.template === WARNINGS_TEMPLATE;
  }

  /** Nothing of a reading of the warnings goes out, so its card never speaks of passing foreign text on. */
  shownReason(pending: PendingConfirmation): PendingConfirmation['reason'] {
    return this.isWarnings(pending) && pending.reason === FOREIGN_OUTWARD_REASON ? undefined : pending.reason;
  }

  /** A card whose title is the question itself, answered with yes or cancel. */
  private asksAQuestion(pending: PendingConfirmation): boolean {
    return pending.plain?.template === SEARCH_TEMPLATE || pending.plain?.template === WARNINGS_TEMPLATE;
  }

  callNoticeKey(notice: CallNotice): string {
    return notice.jobId ? UNKNOWN_JOB_KEY : CALL_NOTICE_KEYS[notice.kind];
  }

  /** The name of a known tool as a key, else the tool's own name, which the translation hands back unchanged. */
  toolTextKey(tool: string): string {
    return TOOL_NAME_KEYS[tool] ?? tool;
  }

  traceToolKey(tool: string): string {
    return TOOL_NAME_KEYS[tool] ?? UNKNOWN_TOOL_NAME_KEY;
  }

  tracesAt(run: RunView, position: number): readonly DecisionTrace[] {
    return withoutAllowedButNotRun(this.conversation.decisions()[run.id] ?? [], run).filter((trace) => trace.afterMessage === position);
  }

  traceKey(trace: DecisionTrace): string {
    return DECISION_TRACE_KEYS[trace.decision];
  }

  stopKey(run: RunView): string | null {
    return run.status === STOPPED ? STOP_REASON_KEYS[run.stopReason] : null;
  }

  distinctTitle(pending: PendingConfirmation): string | null {
    const title = pending.title?.trim() ?? '';
    return title.length > 0 && title !== pending.toolName ? title : null;
  }

  private stopReadingOfGone(runs: readonly RunView[]): void {
    const gone = this.shownRuns.filter((run) => !runs.some((existing) => existing.id === run.id));
    if (untracked(() => gone.some((run) => this.unheardWarnings.reading(run.id)))) this.unheardWarnings.stopReading();
  }

  private watchSize(destroyRef: DestroyRef): void {
    if (typeof ResizeObserver === 'undefined') {
      return;
    }

    const observer = new ResizeObserver((entries) => this.resized(entries[entries.length - 1].contentRect));
    observer.observe(this.chatLog().nativeElement);
    destroyRef.onDestroy(() => observer.disconnect());
  }

  private resized({ width, height }: { width: number; height: number }): void {
    const wasHidden = this.width === 0 || this.height === 0;
    const resizedBox = width !== this.width || height !== this.height;
    this.width = width;
    this.logWidth.set(width);
    this.height = height;
    if (width === 0 || height === 0) {
      return;
    }

    if (wasHidden) {
      this.cameIntoSight();
    } else if (this.conversation.waiting()) {
      if (resizedBox) {
        this.conversation.holdCards();
      }

      if (this.followEnd) {
        this.revealCard();
      }
    }
  }

  private cameIntoSight(): void {
    if (this.conversation.waiting()) {
      this.conversation.holdCards();
      this.revealCard();
    } else if (this.followEnd) {
      this.scrollToEnd();
    }
  }

  private revealCard(): void {
    this.scrollToEnd();
    const actions = this.chatLog().nativeElement.querySelectorAll('.ratio-confirm-actions');
    actions[actions.length - 1]?.scrollIntoView?.({ block: 'nearest' });
  }

  private scrollToEnd(): void {
    const log = this.chatLog().nativeElement;
    const before = log.scrollTop;
    log.scrollTop = log.scrollHeight;
    if (log.scrollTop !== before && this.conversation.waiting()) {
      this.conversation.holdCards();
    }
  }
}
