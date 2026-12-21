// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Application service of Ratio's runs, the HTTP calls of the run routes: starts a run with the owner's message segments (speech and pasted, in order; optionally continuing the conversation of an earlier run),
 * reads a run from a message cursor on, cancels a run and sends the owner's click on a confirmation card. Starting and deciding answer
 * at once with the run's view while the run works on in the background; the page polls with read. The request guard header is added
 * by the app's interceptor.
 */
import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AFTER_PARAM, CANCEL_SEGMENT, ConfirmationDecision, CONFIRMATIONS_SEGMENT, RUNS_PATH } from '../../domain/constants/run.constants';
import { RequestSegment } from '../../domain/models/runs/request-segment.interface';
import { RunView } from '../../domain/models/runs/run-view.interface';

@Injectable({ providedIn: 'root' })
export class RunsService {
  private readonly http = inject(HttpClient);

  start(segments: RequestSegment[], continueRunId: string | null): Observable<RunView> {
    return this.http.post<RunView>(RUNS_PATH, { segments, continueRunId });
  }

  read(runId: string, after: number): Observable<RunView> {
    return this.http.get<RunView>(`${RUNS_PATH}/${runId}`, { params: new HttpParams().set(AFTER_PARAM, after) });
  }

  cancel(runId: string): Observable<RunView> {
    return this.http.post<RunView>(`${RUNS_PATH}/${runId}/${CANCEL_SEGMENT}`, {});
  }

  decide(runId: string, pendingId: string, decision: ConfirmationDecision): Observable<RunView> {
    return this.http.post<RunView>(`${RUNS_PATH}/${runId}/${CONFIRMATIONS_SEGMENT}/${pendingId}`, { decision });
  }
}
