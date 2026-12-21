// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Application service of Ratio's runs: starts a run with the owner's message segments (optionally continuing the conversation of an
 * earlier run), reads a run from a message cursor on, cancels a run and sends the owner's click on a confirmation card.
 */
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ConfirmationDecision } from '../../domain/constants/run.constants';
import { RequestSegment } from '../../domain/models/runs/request-segment.interface';
import { RunView } from '../../domain/models/runs/run-view.interface';
import { DataRunsService } from '../../infrastructure/api/data-runs.service';

@Injectable({ providedIn: 'root' })
export class RunsService {
  private readonly api = inject(DataRunsService);

  start(segments: RequestSegment[], continueRunId: string | null): Observable<RunView> {
    return this.api.start(segments, continueRunId);
  }

  read(runId: string, after: number): Observable<RunView> {
    return this.api.read(runId, after);
  }

  cancel(runId: string): Observable<RunView> {
    return this.api.cancel(runId);
  }

  decide(runId: string, pendingId: string, decision: ConfirmationDecision): Observable<RunView> {
    return this.api.decide(runId, pendingId, decision);
  }
}
