// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The conversation with the orchestrator as a page shows it, shared by the main page and the chat panel; provided per component, so its
 * requests end with the page. It keeps the runs (oldest first), polls a working run every second (only the new messages, from the run's
 * message cursor), reads the memory part again while the memory pass runs (at most MEMORY_POLL_LIMIT times, then state Late), sends the
 * owner's click on a confirmation card (the only way a waiting call runs), cancels, and keeps the decision traces and lapse notices,
 * which the run API does not return. A poll that broke off for another reason than a missing run is taken up again by resume(); a run
 * the server no longer knows counts as stopped; a decision answered with 404 reads the run again (the card may only have been decided
 * already). The server takes one open run per owner: a request it refuses because a card waits brings that run in (restore) and keeps
 * the hint until the run ends, and a waiting run is read again when its last card ran out. A final status is never replaced by a waiting or working one. restore() takes over the current conversation of the server (after a reload or when
 * the window becomes visible): it adds missing runs in run order, never drops a run that works or waits, and drops its answer when the
 * owner sent or closed meanwhile (asked again when that send fails). close() asks the server for a new conversation and clears only what
 * it named; with nothing to name after restore() was used, it first shows the current conversation and reports success only when there
 * is none. forgetClosed() follows a new conversation started in another window. Allow and Decline are blocked while restore() reads and
 * for CARD_HOLD_MS after any change brought a new card (whatever brought it: a first read, the owner's own request, a poll, a
 * decision, a restore) or moved or removed something above a shown card (also a line of an earlier run's memory part or its lapse
 * notice), and whenever the log says so through holdCards() (a card
 * came into sight or the page scrolled); they are also blocked while OpeningHoldService holds after an opening. reset() empties everything at once after a sign-out and drops every request on its way, so
 * no late answer brings text back. Inside another page Allow opens the confirmation in Ratio's own window; when that is gone, the run is
 * read again and nothing is said about the decision here. Cancel takes the newest open run (an older one shown as open is stale).
 * When a run's memory pass is over, the run that holds the line or collecting card of the conversation is read once more.
 * @param runs - The runs of this conversation
 * @param busy - True while a request or a cancel is on its way
 * @param deciding - True while the owner's decision on a card is on its way (the confirmed call runs inside it)
 * @param restoring - True while the current conversation is asked for and its runs are read
 * @param rereading - How many shown waiting runs a restore is still reading again
 * @param held - True for a short time after the cards moved
 * @param decisions - The decision traces per run id
 * @param lapsedRuns - Ids of the runs whose change card lapsed because its item changed
 * @param errorKey - The i18n key of the last failure, or null
 * @param memoryRevision - Counts up when the memory may hold new suggestions: a memory pass ended, a memory part was read again (also after a refused card) or runs from elsewhere came in
 */
import { FRESH_SIGN_IN_HEADER, OWN_PAGE_VALUE } from '@cogiart/common/auth';
import { HttpErrorResponse } from '@angular/common/http';
import { KcShellHostService } from '@cogiart/common/core';
import { KC_FRAME_OUTSIDE, KcFrameOutside } from '@cogiart/common/frame/outside';
import { HEARD_SEGMENT_MARK } from '../../domain/constants/heard.constants';
import { PageShowService } from '../shell/page-show.service';
import { computed, DestroyRef, effect, inject, Injectable, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, defer, finalize, forkJoin, map, MonoTypeOperatorFunction, Observable, of, retry, Subject, switchMap, takeUntil, throwError, timer } from 'rxjs';
import { RATIO_APP_NAME } from '../../domain/constants/common.constants';
import {
  ANSWERED,
  APPROVE,
  AWAITING_CONFIRMATION,
  CARD_HOLD_MS,
  CONFIRM_KIND,
  CONFIRM_RUN_PREFIX,
  ConfirmationDecision,
  ERROR_CARD_WAITING_KEY,
  HTTP_NOT_FOUND,
  POLL_INTERVAL_MS,
  POLL_RETRIES,
  STOPPED,
  WORKING,
  WORKING_CONFIRMED_KEY,
  WORKING_KEY,
} from '../../domain/constants/run.constants';
import { MEMORY_LATE, MEMORY_NONE, MEMORY_PENDING, MEMORY_POLL_LIMIT } from '../../domain/constants/memory.constants';
import { ConnectionNotice } from '../../domain/models/runs/connection-notice.interface';
import { DecisionTrace } from '../../domain/models/runs/decision-trace.interface';
import { PendingConfirmation } from '../../domain/models/runs/pending-confirmation.interface';
import { RequestSegment } from '../../domain/models/runs/request-segment.interface';
import { RunView } from '../../domain/models/runs/run-view.interface';
import { OpeningHoldService } from '../conversations/opening-hold.service';
import { ConversationChannelService } from '../panel/conversation-channel.service';
import { nextCardExpiry } from './card-expiry.helper';
import { cardsAppeared, cardsMoved } from './card-positions.helper';
import { retryTransient } from './retry-transient.helper';
import { runErrorKey, waitingRunIdOf } from './run-error-key.helper';
import { RunsService } from './runs.service';

const isMissing = (error: unknown): boolean => error instanceof HttpErrorResponse && error.status === HTTP_NOT_FOUND;
/** The server takes this only on its own page; other refusals, like that of a recovery session, open no window. */
const isOwnPageRefusal = (error: unknown): boolean =>
  error instanceof HttpErrorResponse && error.headers.get(FRESH_SIGN_IN_HEADER) === OWN_PAGE_VALUE;
const isSettled = (run: RunView): boolean => run.status !== WORKING && run.status !== AWAITING_CONFIRMATION;

const isPassOver = (run: RunView): boolean =>
  run.status === ANSWERED && run.memory.state !== MEMORY_PENDING && run.memory.state !== MEMORY_NONE;

function inRunOrder(runs: readonly RunView[], view: RunView): RunView[] {
  const later = runs.findIndex((run) => view.sequence !== undefined && run.sequence !== undefined && run.sequence > view.sequence);
  const at = later < 0 ? runs.length : later;
  return [...runs.slice(0, at), view, ...runs.slice(at)];
}

@Injectable()
export class RunConversationService {
  private readonly service = inject(RunsService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly channel = inject(ConversationChannelService);
  private readonly openingHold = inject(OpeningHoldService);
  private readonly hosted = inject(KcShellHostService).isHosted;
  private readonly stalled = new Set<string>();
  private readonly resets = new Subject<void>();
  private readonly pages = inject(PageShowService);
  /** The runs this window started and whose page it has not shown yet: only those move the screen, once, never after a reload. */
  private readonly ownPageRuns = new Set<string>();
  private readonly barRuns = new Set<string>();
  private decidingRunId: string | null = null;
  private epoch = 0;
  private restoreEpoch = 0;
  private restoreDropped = false;
  private queuedRestore: (() => void) | null = null;
  private holdTimer: ReturnType<typeof setTimeout> | undefined;
  private restoreFailed = false;
  private followsServer = false;
  private readonly failedReads = signal(0);

  readonly runs = signal<RunView[]>([]);
  readonly busy = signal(false);
  readonly deciding = signal(false);
  readonly restoring = signal(false);
  readonly rereading = signal(0);
  readonly held = signal(false);
  readonly lapsedRuns = signal<ReadonlySet<string>>(new Set());
  readonly decisions = signal<Readonly<Record<string, readonly DecisionTrace[]>>>({});
  readonly errorKey = signal<string | null>(null);
  readonly memoryRevision = signal(0);
  readonly notices = computed<ConnectionNotice[]>(() => this.runs().at(-1)?.notices ?? []);
  private readonly outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  private readonly asking = signal(false);

  /** A card to decide on. Not one whose decision is being carried out: from here, or (with the run at work) from the own window. */
  readonly waiting = computed(() => {
    const decidedHere = this.deciding() && !this.asking();
    return this.runs().some((run) => run.status === AWAITING_CONFIRMATION && run.pending.length > 0 && !(decidedHere && run.id === this.decidingRunId));
  });
  readonly working = computed(() => this.deciding() || this.runs().some((run) => run.status === WORKING));
  readonly activityKey = computed(() => {
    if (this.asking()) {
      return null;
    }

    if (this.deciding()) {
      return WORKING_CONFIRMED_KEY;
    }

    return this.busy() || this.working() ? WORKING_KEY : null;
  });

  constructor() {
    this.destroyRef.onDestroy(() => clearTimeout(this.holdTimer));
    effect(() => {
      const runs = this.runs();
      untracked(() => this.showWished(runs));
    });
    const announced = new Map<string, boolean>();
    const awaiting = new Set<string>();
    effect(() => {
      const runs = this.runs();
      if (!this.hosted()) return;
      untracked(() => {
        this.announceActivity(runs, announced);
        this.announceSettledCards(runs, awaiting);
      });
    });
    effect((onCleanup) => {
      this.failedReads();
      const expiry = nextCardExpiry(this.runs(), Date.now());
      if (expiry === null) {
        return;
      }

      const timeout = setTimeout(() => this.rereadExpired(expiry.runId), expiry.at - Date.now());
      onCleanup(() => clearTimeout(timeout));
    });
  }

  /** A run the bar started: the page it names is the bar's to open, which alone knows whether it still reads aloud. */
  pageForBar(runId: string): void {
    this.barRuns.add(runId);
    this.showWished(this.runs());
  }

  private showWished(runs: readonly RunView[]): void {
    for (const run of runs) {
      if (run.status !== ANSWERED) continue;
      if (this.barRuns.delete(run.id) && run.pageWish) this.channel.announcePageWished({ runId: run.id, wish: run.pageWish });
      if (!this.ownPageRuns.delete(run.id) || !run.pageWish?.jump) continue;
      const heard = run.messages.some((message) => message.segments?.some((segment) => segment[HEARD_SEGMENT_MARK]));
      void this.pages.show(run.pageWish, run.id, true, heard);
    }
  }

  private announceActivity(runs: readonly RunView[], announced: Map<string, boolean>): void {
    for (const run of runs) {
      const open = run.status === WORKING || run.status === AWAITING_CONFIRMATION;
      if (announced.get(run.id) === open) continue;
      announced.set(run.id, open);
      this.channel.announceActivity({ runId: run.id, open });
    }
  }

  private announceSettledCards(runs: readonly RunView[], awaiting: Set<string>): void {
    for (const run of runs) {
      if (run.status === AWAITING_CONFIRMATION) awaiting.add(run.id);
      else if (awaiting.delete(run.id)) this.channel.announceCardSettled();
    }
  }

  reset(): void {
    this.resets.next();
    this.touch();
    clearTimeout(this.holdTimer);
    this.queuedRestore = null;
    this.restoreDropped = false;
    this.restoreFailed = false;
    this.followsServer = false;
    this.decidingRunId = null;
    this.stalled.clear();
    this.runs.set([]);
    this.decisions.set({});
    this.lapsedRuns.set(new Set());
    this.errorKey.set(null);
    this.busy.set(false);
    this.deciding.set(false);
    this.asking.set(false);
    this.restoring.set(false);
    this.rereading.set(0);
    this.held.set(false);
  }

  canDecide(run: RunView): boolean {
    const moving = this.restoring() || this.rereading() > 0 || this.held() || this.openingHold.held();
    return !moving && !this.busy() && !this.deciding() && run.status === AWAITING_CONFIRMATION;
  }

  send(segments: RequestSegment[], accepted: (view: RunView) => void, refused?: () => void, helpWithPromiseId?: string): void {
    this.touch();
    const previous = this.runs().at(-1)?.id ?? null;
    this.lapsedRuns.set(new Set());
    this.track(
      this.service.start(segments, previous, previous === null ? helpWithPromiseId : undefined),
      (view) => {
        this.touch();
        this.ownPageRuns.add(view.id);
        this.append(view);
        accepted(view);
      },
      (error) => {
        refused?.();
        if (waitingRunIdOf(error) === null) this.repeatDroppedRestore();
        else this.restore();
      },
    );
  }

  decide(run: RunView, pending: PendingConfirmation, decision: ConfirmationDecision): void {
    if (!this.canDecide(run)) {
      return;
    }

    this.deciding.set(true);
    this.decidingRunId = run.id;
    this.errorKey.set(null);
    if (decision === APPROVE && this.outside !== null && !pending.allowedInFrame) {
      this.askInOwnWindow(this.outside, run, pending);
      return;
    }

    this.service
      .decide(run.id, pending.id, decision)
      .pipe(this.untilDropped())
      .subscribe({
        next: (view) => {
          this.remember(run, pending, decision);
          this.replace(view);
          this.decided();
          this.pollWhileWorking(view);
        },
        error: (error: unknown) => {
          // The server did not take the yes from this page after all: the own window asks, as for every other tool.
          if (decision === APPROVE && this.outside !== null && isOwnPageRefusal(error)) {
            this.askInOwnWindow(this.outside, run, pending);
            return;
          }

          this.errorKey.set(this.errorKeyOf(error));
          this.decided();
          this.resync(run.id);
        },
      });
  }

  cancel(): void {
    const run = [...this.runs()].reverse().find((existing) => !isSettled(existing));
    if (!run || this.busy()) {
      return;
    }

    this.clearLapsed(run.id);
    this.track(this.service.cancel(run.id), (view) => this.replace(view));
  }

  close(extra: readonly string[] = [], done?: (closed: readonly string[]) => void): void {
    const ids = [...new Set([...this.runs().map((run) => run.id), ...extra])];
    if (ids.length === 0 && !this.followsServer) {
      done?.(ids);
      return;
    }

    if (this.busy()) {
      return;
    }

    if (ids.length === 0) {
      this.showCurrent(done);
      return;
    }

    this.touch();
    this.busy.set(true);
    this.errorKey.set(null);
    this.service
      .close(ids)
      .pipe(
        catchError((error: unknown) => (isMissing(error) ? of(undefined) : throwError(() => error))),
        this.untilDropped(),
      )
      .subscribe({
        next: () => {
          this.touch();
          this.holdIfChanged(() => this.remove(new Set(ids)));
          this.busy.set(false);
          done?.(ids);
        },
        error: (error: unknown) => {
          this.errorKey.set(this.errorKeyOf(error));
          this.busy.set(false);
        },
      });
  }

  restore(anchor: string | null = null, answered?: () => void, keep: string | null = null): void {
    this.followsServer = true;
    this.resume();
    if (this.restoring()) {
      if (this.restoreEpoch !== this.epoch) {
        this.queuedRestore = () => this.restore(anchor, answered, keep);
      }

      return;
    }

    this.restoring.set(true);
    this.restoreDropped = false;
    this.restoreEpoch = this.epoch;
    const epoch = this.epoch;
    this.service
      .current()
      .pipe(
        retryTransient(),
        switchMap((ids) => this.readMissing(anchor === null || ids.includes(anchor) ? ids : [])),
        this.untilDropped(),
      )
      .subscribe({
        next: ({ ids, views }) => {
          if (epoch !== this.epoch) {
            this.restoreDropped = true;
          } else {
            answered?.();
            this.clearRestoreError();
            const waiting = this.runs().filter((run) => run.status === AWAITING_CONFIRMATION && run.id !== this.decidingRunId);
            this.take(ids, views, keep);
            for (const run of waiting.filter((existing) => this.shows(existing.id))) {
              this.reread(run.id, run.messageCount, true);
            }
          }

          this.restoreEnded();
        },
        error: (error: unknown) => {
          this.restoreFailed = true;
          this.errorKey.set(this.errorKeyOf(error));
          this.restoreEnded();
        },
      });
  }

  forgetClosed(): void {
    this.touch();
    this.holdIfChanged(() => this.dropSettled());
    for (const run of this.runs().filter((existing) => existing.status === AWAITING_CONFIRMATION && existing.id !== this.decidingRunId)) {
      this.service
        .read(run.id, 0)
        .pipe(retryTransient(), this.untilDropped())
        .subscribe({
          next: (view) => {
            if (isSettled(view)) {
              this.holdIfChanged(() => this.remove(new Set([view.id])));
            }
          },
          error: (error: unknown) => this.readFailed(run.id, error),
        });
    }
  }

  touch(): void {
    this.epoch++;
  }

  shows(runId: string): boolean {
    return this.runs().some((run) => run.id === runId);
  }

  dropSettled(keep: string | null = null): void {
    const dropped = this.runs().filter((run) => isSettled(run) && run.id !== this.decidingRunId && run.id !== keep);
    this.holdIfChanged(() => this.remove(new Set(dropped.map((run) => run.id))));
  }

  markLapsed(runId: string): void {
    this.holdIfAboveCard(runId, !this.lapsedRuns().has(runId));
    this.lapsedRuns.update((runs) => new Set(runs).add(runId));
  }

  clearLapsed(runId: string): void {
    this.holdIfAboveCard(runId, this.lapsedRuns().has(runId));
    this.lapsedRuns.update((runs) => {
      const rest = new Set(runs);
      rest.delete(runId);
      return rest;
    });
  }

  append(view: RunView): void {
    if (this.shows(view.id)) {
      return;
    }

    this.holdIfChanged(() => this.runs.update((runs) => inRunOrder(runs, view)));
    this.pollWhileWorking(view);
  }

  resume(): void {
    for (const runId of [...this.stalled]) {
      this.stalled.delete(runId);
      const run = this.runs().find((existing) => existing.id === runId);
      if (run) {
        this.errorKey.set(null);
        this.reread(runId, run.messageCount);
      }
    }
  }

  private untilDropped<T>(): MonoTypeOperatorFunction<T> {
    return (source) => source.pipe(takeUntil(this.resets), takeUntilDestroyed(this.destroyRef));
  }

  private remember(run: RunView, pending: PendingConfirmation, decision: ConfirmationDecision): void {
    const trace: DecisionTrace = { afterMessage: run.messages.length, decision, app: pending.connectionName, tool: pending.toolName };
    this.decisions.update((decisions) => ({ ...decisions, [run.id]: [...(decisions[run.id] ?? []), trace] }));
  }

  private reread(runId: string, after: number, blocks = false): void {
    if (blocks) {
      this.rereading.update((count) => count + 1);
    }

    this.service
      .read(runId, after)
      .pipe(
        retryTransient(),
        finalize(() => {
          if (blocks) {
            this.rereading.update((count) => count - 1);
          }
        }),
        this.untilDropped(),
      )
      .subscribe({
        next: (fresh) => {
          const merged = this.appendNew(fresh, after);
          if (merged) {
            this.pollWhileWorking(merged);
          }
        },
        error: (error: unknown) => this.readFailed(runId, error),
      });
  }

  private resync(runId: string): void {
    this.service
      .read(runId, 0)
      .pipe(retryTransient(), this.untilDropped())
      .subscribe({
        next: (view) => {
          this.replace(view);
          this.pollWhileWorking(this.runs().find((run) => run.id === runId) ?? view);
        },
        error: (error: unknown) => this.readFailed(runId, error),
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
        this.untilDropped(),
      )
      .subscribe({
        next: (fresh) => {
          const merged = this.appendNew(fresh, after);
          if (merged) {
            this.pollWhileWorking(merged);
          }
        },
        error: (error: unknown) => {
          this.readFailed(view.id, error);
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
        this.untilDropped(),
      )
      .subscribe({
        next: (fresh) => {
          const current = this.runs().find((run) => run.id === view.id);
          if (!current) {
            return;
          }

          const merged: RunView = { ...current, memory: fresh.memory, aboutMeOffered: fresh.aboutMeOffered };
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
      .pipe(this.untilDropped())
      .subscribe({
        next: (fresh) => {
          const current = this.runs().find((existing) => existing.id === runId);
          if (current) {
            this.replace({ ...current, memory: fresh.memory, aboutMeOffered: fresh.aboutMeOffered });
            this.memoryRevision.update((revision) => revision + 1);
          }
        },
        error: () => undefined,
      });
  }

  reloadShownMemory(): void {
    for (const run of this.runs()) {
      if (run.memory.offered.length > 0 || run.memory.stored.length > 0 || run.memory.dose || run.memory.correction) {
        this.reloadMemory(run.id);
      }
    }
  }

  private markMemoryLate(runId: string): void {
    this.holdIfChanged(() =>
      this.runs.update((runs) =>
        runs.map((existing) => (existing.id === runId ? { ...existing, memory: { ...existing.memory, state: MEMORY_LATE } } : existing)),
      ),
    );
  }

  private appendNew(fresh: RunView, after: number): RunView | null {
    const current = this.runs().find((run) => run.id === fresh.id);
    if (!current || current.messageCount !== after) {
      return current ?? null;
    }

    if (isSettled(current) && !isSettled(fresh)) {
      return current;
    }

    const merged: RunView = { ...fresh, messages: [...current.messages.slice(0, after), ...fresh.messages] };
    this.replace(merged);
    return merged;
  }

  private readFailed(runId: string, error: unknown): void {
    this.errorKey.set(this.errorKeyOf(error));
    if (isMissing(error)) {
      this.holdIfChanged(() =>
        this.runs.update((runs) => runs.map((existing) => (existing.id === runId ? { ...existing, status: STOPPED, pending: [] } : existing))),
      );
    } else {
      this.stalled.add(runId);
      this.failedReads.update((count) => count + 1);
    }
  }

  private askInOwnWindow(outside: KcFrameOutside, run: RunView, pending: PendingConfirmation): void {
    const ref = CONFIRM_RUN_PREFIX + [run.id, pending.id].map((id) => id.replaceAll('-', '')).join('-');
    this.asking.set(true);
    defer(() => outside.confirm({ at: RATIO_APP_NAME, kind: CONFIRM_KIND, ref }))
      .pipe(this.untilDropped())
      .subscribe({
        next: () => {
          this.decided();
          this.resync(run.id);
        },
        error: (error: unknown) => {
          this.errorKey.set(this.errorKeyOf(error));
          this.decided();
          this.resync(run.id);
        },
      });
  }

  private decided(): void {
    this.asking.set(false);
    this.decidingRunId = null;
    this.deciding.set(false);
  }

  private readMissing(ids: readonly string[]): Observable<{ ids: readonly string[]; views: RunView[] }> {
    const reads = ids
      .filter((id) => !this.shows(id))
      .map((id) =>
        this.service.read(id, 0).pipe(
          retryTransient(),
          catchError((error: unknown) => (isMissing(error) ? of(null) : throwError(() => error))),
        ),
      );
    return (reads.length === 0 ? of([]) : forkJoin(reads)).pipe(
      map((views) => ({ ids, views: views.filter((view): view is RunView => view !== null) })),
    );
  }

  private clearRestoreError(): void {
    if (this.restoreFailed) {
      this.restoreFailed = false;
      this.errorKey.set(null);
    }
  }

  private take(ids: readonly string[], views: readonly RunView[], keep: string | null): void {
    if (views.length === 0) {
      return;
    }

    const error = this.errorKey();
    if (!ids.some((id) => this.shows(id))) {
      this.dropSettled(keep);
    }

    for (const view of views) {
      this.append(view);
    }

    this.memoryRevision.update((revision) => revision + 1);
    this.errorKey.set(error);
  }

  private showCurrent(done?: (closed: readonly string[]) => void): void {
    this.touch();
    this.busy.set(true);
    this.errorKey.set(null);
    this.service
      .current()
      .pipe(
        retryTransient(),
        switchMap((ids) => this.readMissing(ids)),
        this.untilDropped(),
      )
      .subscribe({
        next: ({ views }) => {
          this.busy.set(false);
          if (views.length === 0) {
            done?.([]);
            return;
          }

          views.forEach((view) => this.append(view));
        },
        error: (error: unknown) => {
          this.errorKey.set(this.errorKeyOf(error));
          this.busy.set(false);
        },
      });
  }

  private restoreEnded(): void {
    this.restoring.set(false);
    const queued = this.queuedRestore;
    this.queuedRestore = null;
    queued?.();
  }

  private repeatDroppedRestore(): void {
    if (this.restoreDropped || (this.restoring() && this.restoreEpoch !== this.epoch)) {
      this.restoreDropped = false;
      this.restore();
    }
  }

  private holdIfChanged(change: () => void): void {
    const before = this.runs();
    change();
    if (cardsAppeared(before, this.runs()) || cardsMoved(before, this.runs())) {
      this.holdCards();
    }
  }

  private holdIfAboveCard(runId: string, changed: boolean): void {
    const at = this.runs().findIndex((run) => run.id === runId);
    if (changed && at >= 0 && this.runs().slice(at + 1).some((run) => run.pending.length > 0)) {
      this.holdCards();
    }
  }

  holdCards(): void {
    clearTimeout(this.holdTimer);
    this.held.set(true);
    this.holdTimer = setTimeout(() => this.held.set(false), CARD_HOLD_MS);
  }

  private remove(ids: ReadonlySet<string>): void {
    this.runs.update((runs) => runs.filter((run) => !ids.has(run.id)));
    this.decisions.update((decisions) => Object.fromEntries(Object.entries(decisions).filter(([runId]) => !ids.has(runId))));
    this.lapsedRuns.update((runs) => new Set([...runs].filter((runId) => !ids.has(runId))));
    for (const runId of ids) {
      this.stalled.delete(runId);
    }

    if (this.runs().length === 0) {
      this.errorKey.set(null);
    }
  }

  private replace(view: RunView): void {
    if (!isSettled(view) && this.runs().some((run) => run.id === view.id && isSettled(run))) {
      return;
    }

    const settles = isSettled(view) && this.runs().some((run) => run.id === view.id && !isSettled(run));
    const passEnds = isPassOver(view) && this.runs().some((run) => run.id === view.id && !isPassOver(run));
    this.holdIfChanged(() => this.runs.update((runs) => runs.map((existing) => (existing.id === view.id ? view : existing))));
    if (passEnds) {
      this.memoryRevision.update((revision) => revision + 1);
      this.recountAfter(view.id);
    }
    if (settles && this.errorKey() === ERROR_CARD_WAITING_KEY) {
      this.errorKey.set(null);
    }
  }

  private recountAfter(runId: string): void {
    const holder = [...this.runs()].reverse().find((run) => run.memory.dose);
    if (holder && holder.id !== runId) {
      this.reloadMemory(holder.id);
    }
  }

  private rereadExpired(runId: string): void {
    const run = this.runs().find((existing) => existing.id === runId);
    if (run && runId !== this.decidingRunId) {
      this.reread(runId, run.messageCount);
    }
  }

  private track(request: Observable<RunView>, done: (view: RunView) => void, failed?: (error: unknown) => void): void {
    this.busy.set(true);
    this.errorKey.set(null);
    request.pipe(this.untilDropped()).subscribe({
      next: (view) => {
        done(view);
        this.busy.set(false);
      },
      error: (error: unknown) => {
        this.errorKey.set(this.errorKeyOf(error));
        this.busy.set(false);
        failed?.(error);
      },
    });
  }

  private errorKeyOf(error: unknown): string {
    return runErrorKey(error);
  }
}
