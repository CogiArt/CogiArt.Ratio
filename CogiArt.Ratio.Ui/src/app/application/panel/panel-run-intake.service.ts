// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Takes the runs the chat panel hears of (from the address or the bar) into its conversation: each id once, read from the start, a
 * read that failed for a moment repeated like the poll. A run that does not continue a known one starts a new subject: finished runs
 * leave the panel, runs that work or wait stay (also those still being read). A run the server no longer knows (404) is not read
 * again and is reported by missing; one that could not be read is read again by resume(). The panel offers no new conversation while a
 * run is being read, and a run whose read failed is never named in a close (it was never shown). Its card is held like every new card
 * (RunConversationService).
 * Provided per panel, next to its RunConversationService.
 * @param reading - True while a run it heard of is being read; no new conversation then, so no card is cancelled unseen
 * @param expired - True while the conversation is empty because the announced run is no longer known
 */
import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, map, mergeMap, of, Subject, takeUntil } from 'rxjs';
import { AWAITING_CONFIRMATION, HTTP_NOT_FOUND, WORKING } from '../../domain/constants/run.constants';
import { AcceptedRun } from '../../domain/models/panel/accepted-run.interface';
import { RunView } from '../../domain/models/runs/run-view.interface';
import { retryTransient } from '../runs/retry-transient.helper';
import { RunConversationService } from '../runs/run-conversation.service';
import { runErrorKey } from '../runs/run-error-key.helper';
import { RunsService } from '../runs/runs.service';

@Injectable()
export class PanelRunIntakeService {
  private readonly runs = inject(RunsService);
  private readonly conversation = inject(RunConversationService);
  private readonly queue = new Subject<string>();
  private readonly resets = new Subject<void>();
  private readonly pending = new Map<string, number>();
  private readonly unread = new Set<string>();
  private readonly unshown = new Set<string>();
  private subject = 0;

  readonly expired = signal(false);
  readonly reading = signal(false);
  readonly missing = new Subject<string>();

  constructor() {
    this.queue
      .pipe(
        mergeMap((runId) =>
          this.runs.read(runId, 0).pipe(
            retryTransient(),
            map((view) => ({ runId, view, error: null as unknown })),
            catchError((error: unknown) => of({ runId, view: null as RunView | null, error })),
            takeUntil(this.resets),
          ),
        ),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe(({ runId, view, error }) => {
        const subject = this.pending.get(runId);
        if (subject === undefined) return;
        if (view === null) {
          this.failed(runId, error);
          this.noteReading();
          return;
        }
        this.pending.delete(runId);
        this.unshown.delete(runId);
        this.noteReading();
        const current = subject === this.subject || view.status === WORKING || view.status === AWAITING_CONFIRMATION;
        if (!current) return;
        this.conversation.append(view);
      });
  }

  accept({ runId, continuedRunId }: AcceptedRun): void {
    if (this.knows(runId)) return;
    if (continuedRunId === null || !this.knows(continuedRunId)) {
      this.subject++;
      this.conversation.dropSettled();
    }
    this.conversation.touch();
    this.expired.set(false);
    this.pending.set(runId, this.subject);
    this.noteReading();
    this.queue.next(runId);
  }

  pendingIds(): string[] {
    return [...this.pending.keys()].filter((runId) => !this.unshown.has(runId));
  }

  reset(): void {
    this.resets.next();
    this.subject++;
    this.pending.clear();
    this.unread.clear();
    this.unshown.clear();
    this.expired.set(false);
    this.noteReading();
  }

  forget(runIds: readonly string[]): void {
    for (const runId of runIds) {
      this.pending.delete(runId);
      this.unread.delete(runId);
      this.unshown.delete(runId);
    }
    this.noteReading();
    this.expired.set(false);
  }

  resume(): void {
    const unread = [...this.unread];
    this.unread.clear();
    for (const runId of unread) {
      this.conversation.errorKey.set(null);
      this.queue.next(runId);
    }
    this.conversation.resume();
  }

  private noteReading(): void {
    this.reading.set(this.pendingIds().length > 0);
  }

  private knows(runId: string): boolean {
    return this.pending.has(runId) || this.conversation.shows(runId);
  }

  private failed(runId: string, error: unknown): void {
    if (error instanceof HttpErrorResponse && error.status === HTTP_NOT_FOUND) {
      this.pending.delete(runId);
      this.unshown.delete(runId);
      this.missing.next(runId);
      if (this.conversation.runs().length === 0) {
        this.expired.set(true);
        return;
      }
    } else {
      this.unread.add(runId);
      this.unshown.add(runId);
    }
    this.conversation.errorKey.set(runErrorKey(error));
  }
}
