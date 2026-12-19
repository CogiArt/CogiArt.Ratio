// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Main page "Regista": the conversation with the orchestrator. The owner writes a request: what the owner types or dictates is
 * speech; anything pasted, dropped or entered another way becomes a marked, read-only block with a remove button (the kind comes from
 * the input event, never from the text; an input the page cannot classify counts as pasted); the request is sent as these segments in
 * order, and the conversation marks the pasted segments of the owner's messages; the run works in the background and the
 * page polls it every second while it works (only the new messages, from the run's message cursor), with a Cancel button. It shows the
 * owner's and Regista's messages run by run, a confirmation card for every tool call that waits (app, tool, exactly the stored
 * arguments, until when; buttons Allow and Decline, the only way a waiting call runs, enabled only while the run waits; a new request
 * waits until every card is decided), the notices about missing connections or model, the notices about writing calls (may have been
 * carried out: check in the app; not run, a new confirmation is needed; refused; repeat refused; never with a retry button, kept when the
 * run stops), a warning on a card whose tool had an earlier call with an unknown outcome, and why a run stopped. Under an answered run
 * the page shows its memory part (<regista-run-memory>): it reads the run again every second while the memory pass runs, at most
 * MEMORY_POLL_LIMIT times (longer than the pass's 60-second timeout); after that, or when a read still fails after POLL_RETRIES retries
 * (like the run poll), it says the check is late (UI-only state Late). A refused card (HTTP 409) makes the page read that run's memory part
 * again, keeping the card's error text. Cancel stays usable
 * while a confirmed call runs, so the owner can stop it; when a decision request fails, the page reads the run again, because the
 * call may have run on the server meanwhile. Model text is shown by interpolation only. "New conversation" forgets the context of the earlier runs.
 * The conversation fills the page and scrolls on its own, the input stays below it; while the owner reads near the end, new content
 * scrolls into view, otherwise the scroll position stays. Each card the owner decided leaves a one-line trace (allowed or declined, app
 * and tool) where the conversation stood when it was decided; the run API keeps no decided cards, so the page keeps these traces per run
 * until "New conversation". What an allowed call came to stays with the call notices. A small indicator shows while Regista works (or a
 * confirmed call runs); each notice about a connection or the model has a button that opens the settings section where the owner fixes it.
 * @param runs - The runs of this conversation, oldest first
 * @param busy - True while a request or a cancel is on its way
 * @param deciding - True while the owner's decision on a card is on its way (the confirmed call runs inside it)
 * @param decisions - The decision traces per run id, kept on the page because the run API returns only waiting cards
 * @param lapsedRuns - Ids of the runs whose change card lapsed because its item changed; the notice stays under the run until the owner
 * acts on that run's memory part, cancels it or sends a new message (a re-read when the page returns keeps it)
 * @param working - True while a run works in the background or a decision is on its way
 * @param errorKey - The i18n key of the last failure, or null
 * @param segments - The closed segments of the message being written (the open draft follows them as speech); the remove button of each
 * names its block by kind and its number among the blocks of that kind, and the input points to the list with aria-describedby while it exists
 * @param draft - The owner's open words in the input
 * @param activityKey - The i18n key of the working indicator, or null while nothing works
 * @param visible - False while the shell shows another page (the main page stays alive, only hidden); when it turns true again, every
 * run that is not working and has cards or items in its memory part is read once, and only its memory part is replaced (no polling)
 * @param openSettings - Emits the settings section a notice's button opens
 */
import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import {
  afterRenderEffect,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  input,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { Observable, retry, switchMap, timer } from 'rxjs';
import {
  APPROVE,
  AWAITING_CONFIRMATION,
  CALL_NOTICE_KEYS,
  COMPOSITION_EVENT_INPUT_TYPES,
  ConfirmationDecision,
  DECISION_TRACE_KEYS,
  DECLINE,
  ERROR_BUSY_KEY,
  ERROR_FAILED_KEY,
  ERROR_MESSAGE_INVALID_KEY,
  ERROR_NOT_FOUND_KEY,
  EXPIRY_TIME_FORMAT,
  FOLLOW_END_THRESHOLD_PX,
  HTTP_BAD_REQUEST,
  HTTP_CONFLICT,
  HTTP_NOT_FOUND,
  NOTICE_KEYS,
  NOTICE_LINK_KEYS,
  NOTICE_SECTIONS,
  OUTCOME_UNKNOWN,
  OWNER_ROLE,
  PASTED,
  POLL_INTERVAL_MS,
  POLL_RETRIES,
  SEGMENT_REMOVE_PASTED_KEY,
  SEGMENT_REMOVE_SPEECH_KEY,
  STOP_REASON_KEYS,
  STOPPED,
  TEXT_PLAIN,
  WORKING,
  WORKING_CONFIRMED_KEY,
  WORKING_KEY,
} from './run.constants';
import { MEMORY_LATE, MEMORY_PENDING, MEMORY_POLL_LIMIT } from '../memory/memory.constants';
import { SettingsSection } from '../regista.constants';
import { CallNotice } from './call-notice.interface';
import { CompositionState } from './composition-state.interface';
import { compositionValue, hasContent, isTypedChange, isTypedInput, messageSegments, splitInsertion, withPasted } from './composer-segments.helper';
import { RequestSegment } from './request-segment.interface';
import { ConnectionNotice } from './connection-notice.interface';
import { DecisionTrace } from './decision-trace.interface';
import { PendingConfirmation } from './pending-confirmation.interface';
import { RunView } from './run-view.interface';
import { RunsService } from './runs.service';
import { RunMemoryComponent } from './run-memory/run-memory.component';

@Component({
  selector: 'regista-main-page',
  imports: [TranslateModule, DatePipe, RunMemoryComponent],
  templateUrl: './main-page.component.html',
  styleUrl: './main-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MainPageComponent {
  private readonly service = inject(RunsService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly chatLog = viewChild.required<ElementRef<HTMLElement>>('chatLog');
  private followEnd = true;
  private shownItems = 0;
  private typedPending = false;
  private composition: CompositionState | null = null;
  private wasHidden = false;

  readonly visible = input(true);
  readonly openSettings = output<SettingsSection>();

  readonly runs = signal<RunView[]>([]);
  readonly busy = signal(false);
  readonly deciding = signal(false);
  readonly lapsedRuns = signal<ReadonlySet<string>>(new Set());
  readonly decisions = signal<Readonly<Record<string, readonly DecisionTrace[]>>>({});
  readonly errorKey = signal<string | null>(null);
  readonly draft = signal('');
  readonly segments = signal<RequestSegment[]>([]);
  readonly pasted = PASTED;
  readonly ownerRole = OWNER_ROLE;
  readonly approve = APPROVE;
  readonly decline = DECLINE;
  readonly expiryFormat = EXPIRY_TIME_FORMAT;
  readonly outcomeUnknown = OUTCOME_UNKNOWN;
  readonly notices = computed<ConnectionNotice[]>(() => this.runs().at(-1)?.notices ?? []);
  readonly waiting = computed(() => this.runs().some((run) => run.pending.length > 0));
  readonly working = computed(() => this.deciding() || this.runs().some((run) => run.status === WORKING));
  readonly canSend = computed(() => !this.busy() && !this.working() && !this.waiting() && hasContent(this.segments(), this.draft()));
  readonly activityKey = computed(() => {
    if (this.deciding()) {
      return WORKING_CONFIRMED_KEY;
    }

    return this.busy() || this.working() ? WORKING_KEY : null;
  });
  private readonly itemCount = computed(() =>
    this.runs().reduce(
      (count, run) =>
        count +
        run.messages.length +
        run.pending.length +
        run.callNotices.length +
        (this.decisions()[run.id]?.length ?? 0) +
        run.memory.offered.length +
        run.memory.stored.length +
        (run.status === STOPPED ? 1 : 0),
      0,
    ),
  );

  constructor() {
    effect(() => {
      const visible = this.visible();
      const returned = visible && this.wasHidden;
      this.wasHidden = !visible;
      if (returned) {
        untracked(() => this.reloadShownMemory());
      }
    });

    afterRenderEffect(() => {
      const count = this.itemCount();
      const grew = count > this.shownItems;
      this.shownItems = count;
      if (grew && this.followEnd) {
        const log = this.chatLog().nativeElement;
        log.scrollTop = log.scrollHeight;
      }
    });
  }

  onLogScroll(): void {
    const log = this.chatLog().nativeElement;
    this.followEnd = log.scrollHeight - log.scrollTop - log.clientHeight <= FOLLOW_END_THRESHOLD_PX;
  }

  noticeSection(notice: ConnectionNotice): SettingsSection {
    return NOTICE_SECTIONS[notice.kind];
  }

  noticeLinkKey(notice: ConnectionNotice): string {
    return NOTICE_LINK_KEYS[this.noticeSection(notice)];
  }

  noticeKey(notice: ConnectionNotice): string {
    return NOTICE_KEYS[notice.kind];
  }

  callNoticeKey(notice: CallNotice): string {
    return CALL_NOTICE_KEYS[notice.kind];
  }

  tracesAt(run: RunView, position: number): readonly DecisionTrace[] {
    return (this.decisions()[run.id] ?? []).filter((trace) => trace.afterMessage === position);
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

  canDecide(run: RunView): boolean {
    return !this.busy() && !this.deciding() && run.status === AWAITING_CONFIRMATION;
  }

  send(): void {
    if (!this.canSend()) {
      return;
    }

    const segments = messageSegments(this.segments(), this.draft());
    const previous = this.runs().at(-1)?.id ?? null;
    this.followEnd = true;
    this.lapsedRuns.set(new Set());
    this.track(this.service.start(segments, previous), (view) => {
      this.runs.update((runs) => [...runs, view]);
      this.segments.set([]);
      this.draft.set('');
      this.pollWhileWorking(view);
    });
  }

  onBeforeInput(event: Event): void {
    const input = event as InputEvent;
    if (isTypedInput(input.inputType)) {
      this.typedPending = true;
      return;
    }

    this.takePasted(event, input.data ?? input.dataTransfer?.getData(TEXT_PLAIN) ?? '');
  }

  onCompositionStart(event: Event): void {
    const input = event.target as HTMLTextAreaElement;
    const text = this.draft();
    const start = input.selectionStart ?? text.length;
    const end = input.selectionEnd ?? text.length;
    this.composition = { before: text.slice(0, start), after: text.slice(end) };
  }

  onCompositionEnd(event: Event): void {
    const input = event.target as HTMLTextAreaElement;
    const composition = this.composition;
    this.composition = null;
    if (composition === null || input.value === this.draft()) {
      return;
    }

    const expected = compositionValue(composition, (event as CompositionEvent).data ?? '');
    if (input.value === expected) {
      this.draft.set(expected);
      return;
    }

    this.takeInsertion(input, expected);
  }

  onInput(event: Event): void {
    const input = event.target as HTMLTextAreaElement;
    const inputEvent = event as InputEvent;
    const inputType = inputEvent.inputType ?? '';
    const typedEvent = this.typedPending && isTypedInput(inputType);
    this.typedPending = false;
    if (typedEvent && this.composition !== null && COMPOSITION_EVENT_INPUT_TYPES.has(inputType)) {
      const expected = compositionValue(this.composition, inputEvent.data ?? '');
      if (input.value === expected) {
        this.draft.set(expected);
        return;
      }

      this.composition = null;
      this.takeInsertion(input, expected);
      return;
    }

    const insertion = splitInsertion(this.draft(), input.value);
    if (typedEvent && isTypedChange(inputType, inputEvent.data ?? null, insertion.inserted)) {
      this.draft.set(input.value);
      return;
    }

    this.takeInsertion(input, this.draft());
  }

  onPaste(event: Event): void {
    this.takePasted(event, (event as ClipboardEvent).clipboardData?.getData(TEXT_PLAIN) ?? '');
  }

  onDrop(event: Event): void {
    this.takePasted(event, (event as DragEvent).dataTransfer?.getData(TEXT_PLAIN) ?? '');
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

  decide(run: RunView, pending: PendingConfirmation, decision: ConfirmationDecision): void {
    if (!this.canDecide(run)) {
      return;
    }

    this.deciding.set(true);
    this.errorKey.set(null);
    this.service
      .decide(run.id, pending.id, decision)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (view) => {
          this.remember(run, pending, decision);
          this.replace(view);
          this.deciding.set(false);
          this.pollWhileWorking(view);
        },
        error: (error: unknown) => {
          this.errorKey.set(this.errorKeyOf(error));
          this.deciding.set(false);
          if (error instanceof HttpErrorResponse && error.status === HTTP_NOT_FOUND) {
            this.runs.update((runs) => runs.map((existing) => (existing.id === run.id ? { ...existing, pending: [] } : existing)));
            return;
          }

          this.resync(run.id);
        },
      });
  }

  cancel(): void {
    const run = this.runs().find((existing) => existing.status === WORKING || existing.status === AWAITING_CONFIRMATION);
    if (!run || this.busy()) {
      return;
    }

    this.clearLapsed(run.id);
    this.track(this.service.cancel(run.id), (view) => this.replace(view));
  }

  startOver(): void {
    this.followEnd = true;
    this.runs.set([]);
    this.decisions.set({});
    this.lapsedRuns.set(new Set());
    this.errorKey.set(null);
  }

  markLapsed(runId: string): void {
    this.lapsedRuns.update((runs) => new Set(runs).add(runId));
  }

  clearLapsed(runId: string): void {
    this.lapsedRuns.update((runs) => {
      const rest = new Set(runs);
      rest.delete(runId);
      return rest;
    });
  }

  private remember(run: RunView, pending: PendingConfirmation, decision: ConfirmationDecision): void {
    const trace: DecisionTrace = { afterMessage: run.messages.length, decision, app: pending.connectionName, tool: pending.toolName };
    this.decisions.update((decisions) => ({ ...decisions, [run.id]: [...(decisions[run.id] ?? []), trace] }));
  }

  private takeInsertion(input: HTMLTextAreaElement, previous: string): void {
    const insertion = splitInsertion(previous, input.value);
    if (insertion.inserted.length === 0) {
      this.draft.set(input.value);
      return;
    }

    this.segments.update((segments) => withPasted(segments, insertion.before, insertion.inserted));
    this.setDraft(input, insertion.after);
  }

  private takePasted(event: Event, pasted: string): void {
    event.preventDefault();
    if (pasted.trim().length === 0) {
      return;
    }

    this.typedPending = false;
    this.composition = null;
    const input = event.target as HTMLTextAreaElement;
    const text = this.draft();
    const start = input.selectionStart ?? text.length;
    this.segments.update((segments) => withPasted(segments, text.slice(0, start), pasted));
    this.setDraft(input, text.slice(start));
  }

  private setDraft(input: HTMLTextAreaElement, text: string): void {
    this.draft.set(text);
    input.value = text;
  }

  private resync(runId: string): void {
    this.service
      .read(runId, 0)
      .pipe(retry({ count: POLL_RETRIES, delay: POLL_INTERVAL_MS }), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (view) => {
          this.replace(view);
          this.pollWhileWorking(view);
        },
        error: () => undefined,
      });
  }

  private pollWhileWorking(view: RunView): void {
    if (view.status !== WORKING) {
      this.pollMemory(view, MEMORY_POLL_LIMIT);
      return;
    }

    const after = view.messageCount;
    timer(POLL_INTERVAL_MS)
      .pipe(
        switchMap(() => this.service.read(view.id, after)),
        retry({ count: POLL_RETRIES, delay: POLL_INTERVAL_MS }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (fresh) => {
          const merged = this.appendNew(fresh, after);
          if (merged) {
            this.pollWhileWorking(merged);
          }
        },
        error: (error: unknown) => {
          this.errorKey.set(this.errorKeyOf(error));
          if (error instanceof HttpErrorResponse && error.status === HTTP_NOT_FOUND) {
            this.runs.update((runs) => runs.map((existing) => (existing.id === view.id ? { ...existing, status: STOPPED, pending: [] } : existing)));
          }
        },
      });
  }

  private pollMemory(view: RunView, remaining: number): void {
    if (view.memory.state !== MEMORY_PENDING) {
      return;
    }

    if (remaining <= 0) {
      this.replace({ ...view, memory: { ...view.memory, state: MEMORY_LATE } });
      return;
    }

    timer(POLL_INTERVAL_MS)
      .pipe(
        switchMap(() => this.service.read(view.id, view.messageCount)),
        retry({ count: POLL_RETRIES, delay: POLL_INTERVAL_MS }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (fresh) => {
          const current = this.runs().find((run) => run.id === view.id);
          if (!current) {
            return;
          }

          const merged: RunView = { ...current, memory: fresh.memory };
          this.replace(merged);
          this.pollMemory(merged, remaining - 1);
        },
        error: () => this.markMemoryLate(view.id),
      });
  }

  reloadMemory(runId: string): void {
    const run = this.runs().find((existing) => existing.id === runId);
    if (!run || run.status === WORKING) {
      return;
    }

    this.service
      .read(runId, run.messageCount)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (fresh) => {
          const current = this.runs().find((existing) => existing.id === runId);
          if (current) {
            this.replace({ ...current, memory: fresh.memory });
          }
        },
        error: () => undefined,
      });
  }

  private reloadShownMemory(): void {
    for (const run of this.runs()) {
      if (run.memory.offered.length > 0 || run.memory.stored.length > 0) {
        this.reloadMemory(run.id);
      }
    }
  }

  private markMemoryLate(runId: string): void {
    this.runs.update((runs) =>
      runs.map((existing) => (existing.id === runId ? { ...existing, memory: { ...existing.memory, state: MEMORY_LATE } } : existing)),
    );
  }

  private appendNew(fresh: RunView, after: number): RunView | null {
    const current = this.runs().find((run) => run.id === fresh.id);
    if (!current || current.messageCount !== after) {
      return current ?? null;
    }

    const merged: RunView = { ...fresh, messages: [...current.messages.slice(0, after), ...fresh.messages] };
    this.replace(merged);
    return merged;
  }

  private replace(view: RunView): void {
    this.runs.update((runs) => runs.map((existing) => (existing.id === view.id ? view : existing)));
  }

  private track(request: Observable<RunView>, done: (view: RunView) => void): void {
    this.busy.set(true);
    this.errorKey.set(null);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (view) => {
        done(view);
        this.busy.set(false);
      },
      error: (error: unknown) => {
        this.errorKey.set(this.errorKeyOf(error));
        this.busy.set(false);
      },
    });
  }

  private errorKeyOf(error: unknown): string {
    const status = error instanceof HttpErrorResponse ? error.status : 0;
    if (status === HTTP_CONFLICT) {
      return ERROR_BUSY_KEY;
    }

    if (status === HTTP_BAD_REQUEST) {
      return ERROR_MESSAGE_INVALID_KEY;
    }

    return status === HTTP_NOT_FOUND ? ERROR_NOT_FOUND_KEY : ERROR_FAILED_KEY;
  }
}
