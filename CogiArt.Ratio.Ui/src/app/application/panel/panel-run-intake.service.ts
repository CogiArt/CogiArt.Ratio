// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Takes the runs the chat panel hears of (from the address or the bar) into its conversation: each id once, read from the start one
 * after the other. A run that does not continue a known one replaces the conversation. A run the server no longer knows (404) is not
 * read again; one that could not be read for another reason (no session, server away) is read again by resume().
 * Provided per panel, next to its RunConversationService.
 * @param expired - True while the conversation is empty because the announced run is no longer known
 */
import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, concatMap, map, of, Subject } from 'rxjs';
import { HTTP_NOT_FOUND } from '../../domain/constants/run.constants';
import { AcceptedRun } from '../../domain/models/panel/accepted-run.interface';
import { RunView } from '../../domain/models/runs/run-view.interface';
import { RunConversationService } from '../runs/run-conversation.service';
import { runErrorKey } from '../runs/run-error-key.helper';
import { RunsService } from '../runs/runs.service';

@Injectable()
export class PanelRunIntakeService {
  private readonly runs = inject(RunsService);
  private readonly conversation = inject(RunConversationService);
  private readonly queue = new Subject<{ runId: string; generation: number }>();
  private readonly known = new Set<string>();
  private unread: string[] = [];
  private generation = 0;

  readonly expired = signal(false);

  constructor() {
    this.queue
      .pipe(
        concatMap(({ runId, generation }) =>
          this.runs.read(runId, 0).pipe(
            map((view) => ({ runId, generation, view, error: null as unknown })),
            catchError((error: unknown) => of({ runId, generation, view: null as RunView | null, error })),
          ),
        ),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe(({ runId, generation, view, error }) => {
        if (generation !== this.generation) return;
        if (view !== null) {
          this.conversation.append(view);
        } else {
          this.failed(runId, error);
        }
      });
  }

  accept({ runId, continuedRunId }: AcceptedRun): void {
    if (this.known.has(runId)) return;
    if (continuedRunId === null || !this.known.has(continuedRunId)) this.reset();
    this.expired.set(false);
    this.known.add(runId);
    this.queue.next({ runId, generation: this.generation });
  }

  reset(): void {
    this.generation++;
    this.known.clear();
    this.unread = [];
    this.expired.set(false);
    this.conversation.startOver();
  }

  resume(): void {
    const unread = this.unread;
    this.unread = [];
    for (const runId of unread) {
      this.conversation.errorKey.set(null);
      this.queue.next({ runId, generation: this.generation });
    }
    this.conversation.resume();
  }

  private failed(runId: string, error: unknown): void {
    if (error instanceof HttpErrorResponse && error.status === HTTP_NOT_FOUND) {
      this.known.delete(runId);
      if (this.conversation.runs().length === 0) {
        this.expired.set(true);
        return;
      }
    } else {
      this.unread.push(runId);
    }
    this.conversation.errorKey.set(runErrorKey(error));
  }
}
