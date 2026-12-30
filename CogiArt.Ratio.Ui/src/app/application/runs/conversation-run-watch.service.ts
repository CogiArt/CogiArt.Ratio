// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Follows the one run of the input bar while a spoken conversation is on, because the bar shows no conversation of its own: whether
 * it still works or waits for a confirmation card. A run that was just taken counts as working until the first read says otherwise;
 * the watch ends with the run, on a run the server no longer knows and after the retries of a failing read, so it never stays busy.
 * @param runId - The run to follow
 */
import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { exhaustMap, retry, Subscription, takeWhile, throwError, timer } from 'rxjs';
import { AWAITING_CONFIRMATION, HTTP_NOT_FOUND, POLL_INTERVAL_MS, POLL_RETRIES, RunStatus, WORKING } from '../../domain/constants/run.constants';
import { RunsService } from './runs.service';

@Injectable()
export class ConversationRunWatchService {
  private readonly runs = inject(RunsService);
  private readonly status = signal<RunStatus | null>(null);
  private following: Subscription | null = null;
  private runId: string | null = null;

  readonly working = computed(() => this.status() === WORKING);
  readonly cardOpen = computed(() => this.status() === AWAITING_CONFIRMATION);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.stop());
  }

  watched(): string | null {
    return this.runId;
  }

  follow(runId: string, status: RunStatus = WORKING): void {
    this.stop();
    this.runId = runId;
    this.status.set(status);
    this.following = timer(POLL_INTERVAL_MS, POLL_INTERVAL_MS)
      .pipe(
        exhaustMap(() => this.runs.read(runId, 0)),
        retry({
          count: POLL_RETRIES,
          resetOnSuccess: true,
          delay: (error: unknown) => (error instanceof HttpErrorResponse && error.status === HTTP_NOT_FOUND ? throwError(() => error) : timer(POLL_INTERVAL_MS)),
        }),
        takeWhile((run) => run.status === WORKING || run.status === AWAITING_CONFIRMATION, true),
      )
      .subscribe({
        next: (run) => this.status.set(run.status),
        error: () => this.status.set(null),
      });
  }

  stop(): void {
    this.following?.unsubscribe();
    this.following = null;
    this.runId = null;
    this.status.set(null);
  }
}
