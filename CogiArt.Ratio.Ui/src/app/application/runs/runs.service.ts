// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Application service of Ratio's runs, the HTTP calls of the run routes: starts a run with the owner's message segments (speech and pasted, in order; optionally continuing the conversation of an earlier run; a new one may name a line the owner wants help with),
 * reads a run from a message cursor on, names the runs of the current conversation and closes it, cancels a run and sends the owner's click on a confirmation card. Starting and deciding answer
 * at once with the run's view while the run works on in the background; the page polls with read. The request guard header is added
 * by the app's interceptor.
 */
import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { kcBackgroundContext } from '@cogiart/common/core';
import { map, Observable } from 'rxjs';
import {
  AFTER_PARAM,
  CANCEL_SEGMENT,
  CLOSE_RUNS_PATH,
  ConfirmationDecision,
  CONFIRMATIONS_SEGMENT,
  CURRENT_RUNS_PATH,
  RUNS_PATH,
} from '../../domain/constants/run.constants';
import { CurrentRuns } from '../../domain/models/runs/current-runs.interface';
import { RequestSegment } from '../../domain/models/runs/request-segment.interface';
import { PageShowService } from '../shell/page-show.service';
import { RunView } from '../../domain/models/runs/run-view.interface';

@Injectable({ providedIn: 'root' })
export class RunsService {
  private readonly http = inject(HttpClient);
  private readonly pages = inject(PageShowService);

  /** The one way a run starts: what this window can show always goes with it. */
  start(segments: RequestSegment[], continueRunId: string | null, helpWithPromiseId?: string): Observable<RunView> {
    const help = helpWithPromiseId === undefined ? {} : { helpWithPromiseId };
    const roles = this.pages.roles();
    return this.http.post<RunView>(RUNS_PATH, {
      segments,
      continueRunId,
      ...help,
      pageReach: this.pages.reach(),
      ...(roles === undefined ? {} : { pageRoles: roles }),
    });
  }

  /** @param background - True when nobody waits for the answer: the server does not count the read as use */
  read(runId: string, after: number, background = false): Observable<RunView> {
    return this.http.get<RunView>(`${RUNS_PATH}/${runId}`, {
      params: new HttpParams().set(AFTER_PARAM, after),
      context: kcBackgroundContext(background),
    });
  }

  current(): Observable<string[]> {
    return this.http.get<CurrentRuns | null>(CURRENT_RUNS_PATH).pipe(map((current) => current?.runIds ?? []));
  }

  close(runIds: readonly string[]): Observable<void> {
    return this.http.post<void>(CLOSE_RUNS_PATH, { runIds });
  }

  cancel(runId: string): Observable<RunView> {
    return this.http.post<RunView>(`${RUNS_PATH}/${runId}/${CANCEL_SEGMENT}`, {});
  }

  decide(runId: string, pendingId: string, decision: ConfirmationDecision): Observable<RunView> {
    return this.http.post<RunView>(`${RUNS_PATH}/${runId}/${CONFIRMATIONS_SEGMENT}/${pendingId}`, { decision });
  }
}
