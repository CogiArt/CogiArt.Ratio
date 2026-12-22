// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The conversation with the orchestrator as a page shows it, shared by the main page and the chat panel; provided per component, so its
 * requests end with the page. It keeps the runs (oldest first), polls a working run every second (only the new messages, from the run's
 * message cursor), reads the memory part again while the memory pass runs (at most MEMORY_POLL_LIMIT times, then state Late), sends the
 * owner's click on a confirmation card (the only way a waiting call runs), cancels, and keeps the decision traces and lapse notices,
 * which the run API does not return. A poll that broke off for another reason than a missing run is taken up again by resume().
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
import { Observable, retry, switchMap, timer } from 'rxjs';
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
import { runErrorKey } from './run-error-key.helper';
import { RunsService } from './runs.service';

@Injectable()
export class RunConversationService {
  private readonly service = inject(RunsService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly stalled = new Set<string>();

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
    const previous = this.runs().at(-1)?.id ?? null;
    this.lapsedRuns.set(new Set());
    this.track(this.service.start(segments, previous), (view) => {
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
    const run =
      this.runs().find((existing) => existing.status === WORKING) ??
      this.runs().find((existing) => existing.status === AWAITING_CONFIRMATION);
    if (!run || this.busy()) {
      return;
    }

    this.clearLapsed(run.id);
    this.track(this.service.cancel(run.id), (view) => this.replace(view));
  }

  startOver(): void {
    this.stalled.clear();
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

  append(view: RunView): void {
    this.runs.update((runs) => [...runs, view]);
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
      .pipe(retry({ count: POLL_RETRIES, delay: POLL_INTERVAL_MS }), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (fresh) => {
          const merged = this.appendNew(fresh, after);
          if (merged) {
            this.pollWhileWorking(merged);
          }
        },
        error: (error: unknown) => {
          this.stalled.add(runId);
          this.errorKey.set(this.errorKeyOf(error));
        },
      });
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
        error: () => this.stalled.add(runId),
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
          } else {
            this.stalled.add(view.id);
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
    return runErrorKey(error);
  }
}
