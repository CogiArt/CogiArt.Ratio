// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The conversation with the orchestrator as a page shows it, shared by the main page and the chat panel; provided per component, so its
 * requests end with the page. It keeps the runs (oldest first), polls a working run every second (only the new messages, from the run's
 * message cursor), reads the memory part again while the memory pass runs (at most MEMORY_POLL_LIMIT times, then state Late), sends the
 * owner's click on a confirmation card (the only way a waiting call runs), cancels, and keeps the decision traces and lapse notices,
 * which the run API does not return. A poll that broke off for another reason than a missing run is taken up again by resume(); a run
 * the server no longer knows counts as stopped. restore() takes over the current conversation of the server (after a reload or when
 * the window becomes visible): it adds missing runs in run order, never drops a run that works or waits, and drops its answer when the
 * owner sent or closed meanwhile. close() asks the server for a new conversation and clears only what it named. Cancel takes the run
 * whose decision is on its way, else the working one, else the newest waiting one. Once restore() was used, a page that is left with
 * no run working or waiting (decision, cancel, close) asks again and adds an older conversation with an open card, dropping nothing.
 * @param runs - The runs of this conversation
 * @param busy - True while a request or a cancel is on its way
 * @param deciding - True while the owner's decision on a card is on its way (the confirmed call runs inside it)
 * @param decisions - The decision traces per run id
 * @param lapsedRuns - Ids of the runs whose change card lapsed because its item changed
 * @param errorKey - The i18n key of the last failure, or null
 */
import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, finalize, forkJoin, map, Observable, of, retry, switchMap, throwError, timer } from 'rxjs';
import {
  AWAITING_CONFIRMATION,
  ConfirmationDecision,
  HTTP_NOT_FOUND,
  POLL_INTERVAL_MS,
  POLL_RETRIES,
  STOPPED,
  WORKING,
  WORKING_CONFIRMED_KEY,
  WORKING_KEY,
} from '../../domain/constants/run.constants';
import { MEMORY_LATE, MEMORY_PENDING, MEMORY_POLL_LIMIT } from '../../domain/constants/memory.constants';
import { ConnectionNotice } from '../../domain/models/runs/connection-notice.interface';
import { DecisionTrace } from '../../domain/models/runs/decision-trace.interface';
import { PendingConfirmation } from '../../domain/models/runs/pending-confirmation.interface';
import { RequestSegment } from '../../domain/models/runs/request-segment.interface';
import { RunView } from '../../domain/models/runs/run-view.interface';
import { retryTransient } from './retry-transient.helper';
import { runErrorKey } from './run-error-key.helper';
import { RunsService } from './runs.service';

const isMissing = (error: unknown): boolean => error instanceof HttpErrorResponse && error.status === HTTP_NOT_FOUND;
const isSettled = (run: RunView): boolean => run.status !== WORKING && run.status !== AWAITING_CONFIRMATION;

function inRunOrder(runs: readonly RunView[], view: RunView): RunView[] {
  const later = runs.findIndex((run) => view.sequence !== undefined && run.sequence !== undefined && run.sequence > view.sequence);
  const at = later < 0 ? runs.length : later;
  return [...runs.slice(0, at), view, ...runs.slice(at)];
}

@Injectable()
export class RunConversationService {
  private readonly service = inject(RunsService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly stalled = new Set<string>();
  private decidingRunId: string | null = null;
  private epoch = 0;
  private restoring = false;
  private restoreFailed = false;
  private followsServer = false;

  readonly runs = signal<RunView[]>([]);
  readonly busy = signal(false);
  readonly deciding = signal(false);
  readonly lapsedRuns = signal<ReadonlySet<string>>(new Set());
  readonly decisions = signal<Readonly<Record<string, readonly DecisionTrace[]>>>({});
  readonly errorKey = signal<string | null>(null);
  readonly notices = computed<ConnectionNotice[]>(() => this.runs().at(-1)?.notices ?? []);
  readonly waiting = computed(() => this.runs().some((run) => run.pending.length > 0));
  readonly working = computed(() => this.deciding() || this.runs().some((run) => run.status === WORKING));
  readonly activityKey = computed(() => {
    if (this.deciding()) {
      return WORKING_CONFIRMED_KEY;
    }

    return this.busy() || this.working() ? WORKING_KEY : null;
  });

  canDecide(run: RunView): boolean {
    return !this.busy() && !this.deciding() && run.status === AWAITING_CONFIRMATION;
  }

  send(segments: RequestSegment[], accepted: () => void): void {
    this.touch();
    const previous = this.runs().at(-1)?.id ?? null;
    this.lapsedRuns.set(new Set());
    this.track(this.service.start(segments, previous), (view) => {
      this.touch();
      this.runs.update((runs) => [...runs, view]);
      accepted();
      this.pollWhileWorking(view);
    });
  }

  decide(run: RunView, pending: PendingConfirmation, decision: ConfirmationDecision): void {
    if (!this.canDecide(run)) {
      return;
    }

    this.deciding.set(true);
    this.decidingRunId = run.id;
    this.errorKey.set(null);
    this.service
      .decide(run.id, pending.id, decision)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (view) => {
          this.remember(run, pending, decision);
          this.replace(view);
          this.decided();
          this.pollWhileWorking(view);
        },
        error: (error: unknown) => {
          this.errorKey.set(this.errorKeyOf(error));
          this.decided();
          if (error instanceof HttpErrorResponse && error.status === HTTP_NOT_FOUND) {
            this.runs.update((runs) => runs.map((existing) => (existing.id === run.id ? { ...existing, pending: [] } : existing)));
            return;
          }

          this.resync(run.id);
        },
      });
  }

  cancel(): void {
    const runs = this.runs();
    const run =
      (this.decidingRunId === null ? undefined : runs.find((existing) => existing.id === this.decidingRunId)) ??
      runs.find((existing) => existing.status === WORKING) ??
      [...runs].reverse().find((existing) => existing.status === AWAITING_CONFIRMATION);
    if (!run || this.busy()) {
      return;
    }

    this.clearLapsed(run.id);
    this.track(this.service.cancel(run.id), (view) => this.replace(view));
  }

  close(extra: readonly string[] = [], done?: (closed: readonly string[]) => void): void {
    const ids = [...new Set([...this.runs().map((run) => run.id), ...extra])];
    if (ids.length === 0) {
      done?.(ids);
      return;
    }

    if (this.busy()) {
      return;
    }

    this.touch();
    this.busy.set(true);
    this.errorKey.set(null);
    this.service
      .close(ids)
      .pipe(
        catchError((error: unknown) => (isMissing(error) ? of(undefined) : throwError(() => error))),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => {
          this.touch();
          this.remove(new Set(ids));
          this.busy.set(false);
          done?.(ids);
          this.revealOpenCards();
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
    if (this.restoring) {
      return;
    }

    this.restoring = true;
    const epoch = this.epoch;
    this.service
      .current()
      .pipe(
        retryTransient(),
        switchMap((ids) => this.readMissing(anchor === null || ids.includes(anchor) ? ids : [])),
        finalize(() => (this.restoring = false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: ({ ids, views }) => {
          if (epoch !== this.epoch) {
            return;
          }

          answered?.();
          this.clearRestoreError();
          const waiting = this.runs().filter((run) => run.status === AWAITING_CONFIRMATION && run.id !== this.decidingRunId);
          this.take(ids, views, keep);
          for (const run of waiting.filter((existing) => this.shows(existing.id))) {
            this.reread(run.id, run.messageCount);
          }
        },
        error: (error: unknown) => {
          this.restoreFailed = true;
          this.errorKey.set(this.errorKeyOf(error));
        },
      });
  }

  touch(): void {
    this.epoch++;
  }

  shows(runId: string): boolean {
    return this.runs().some((run) => run.id === runId);
  }

  dropSettled(keep: string | null = null): void {
    const dropped = this.runs().filter((run) => isSettled(run) && run.id !== this.decidingRunId && run.id !== keep);
    this.remove(new Set(dropped.map((run) => run.id)));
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

  append(view: RunView): void {
    if (this.shows(view.id)) {
      return;
    }

    this.runs.update((runs) => inRunOrder(runs, view));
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

  private remember(run: RunView, pending: PendingConfirmation, decision: ConfirmationDecision): void {
    const trace: DecisionTrace = { afterMessage: run.messages.length, decision, app: pending.connectionName, tool: pending.toolName };
    this.decisions.update((decisions) => ({ ...decisions, [run.id]: [...(decisions[run.id] ?? []), trace] }));
  }

  private reread(runId: string, after: number): void {
    this.service
      .read(runId, after)
      .pipe(retryTransient(), takeUntilDestroyed(this.destroyRef))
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
      .pipe(retryTransient(), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (view) => {
          this.replace(view);
          this.pollWhileWorking(view);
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

  reloadShownMemory(): void {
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

  private readFailed(runId: string, error: unknown): void {
    this.errorKey.set(this.errorKeyOf(error));
    if (isMissing(error)) {
      this.runs.update((runs) => runs.map((existing) => (existing.id === runId ? { ...existing, status: STOPPED, pending: [] } : existing)));
    } else {
      this.stalled.add(runId);
    }
  }

  private decided(): void {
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

  private revealOpenCards(): void {
    if (!this.followsServer || this.runs().some((run) => !isSettled(run))) {
      return;
    }

    const epoch = this.epoch;
    this.service
      .current()
      .pipe(
        retryTransient(),
        switchMap((ids) => this.readMissing(ids)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: ({ views }) => {
          if (epoch !== this.epoch || views.every(isSettled)) {
            return;
          }

          for (const view of views) {
            this.append(view);
          }
        },
        error: () => undefined,
      });
  }

  private take(ids: readonly string[], views: readonly RunView[], keep: string | null): void {
    if (views.length === 0) {
      return;
    }

    if (!ids.some((id) => this.shows(id))) {
      this.dropSettled(keep);
    }

    for (const view of views) {
      this.append(view);
    }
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
    const settles = isSettled(view) && this.runs().some((run) => run.id === view.id && !isSettled(run));
    this.runs.update((runs) => runs.map((existing) => (existing.id === view.id ? view : existing)));
    if (settles) {
      this.revealOpenCards();
    }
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
    return runErrorKey(error);
  }
}
