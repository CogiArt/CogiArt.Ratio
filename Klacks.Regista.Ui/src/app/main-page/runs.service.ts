// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Talks to Regista's run routes: starts a run with the owner's message (optionally continuing the conversation of an earlier run) and
 * sends the owner's click on a confirmation card. Each call answers with the run's view once the run answered, stopped or waits again;
 * the request guard header is added by the app's interceptor.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ConfirmationDecision, CONFIRMATIONS_SEGMENT, RUNS_PATH } from './run.constants';
import { RunView } from './run-view.interface';

@Injectable({ providedIn: 'root' })
export class RunsService {
  private readonly http = inject(HttpClient);

  start(message: string, continueRunId: string | null): Observable<RunView> {
    return this.http.post<RunView>(RUNS_PATH, { message, continueRunId });
  }

  decide(runId: string, pendingId: string, decision: ConfirmationDecision): Observable<RunView> {
    return this.http.post<RunView>(`${RUNS_PATH}/${runId}/${CONFIRMATIONS_SEGMENT}/${pendingId}`, { decision });
  }
}
