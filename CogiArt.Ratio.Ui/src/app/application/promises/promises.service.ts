// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The HTTP calls of the promises: the state with its lines, switching the daily search on and off, and the owner's click on a line.
 * Every call answers the new state.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import {
  PromiseDecision,
  PROMISES_DECISION_SEGMENT,
  PROMISES_OFF_SEGMENT,
  PROMISES_ON_SEGMENT,
  PROMISES_PATH,
} from '../../domain/constants/promise.constants';
import { PromiseState } from '../../domain/models/promises/promise-state.interface';

@Injectable({ providedIn: 'root' })
export class PromisesService {
  private readonly http = inject(HttpClient);

  read(): Observable<PromiseState> {
    return this.http.get<PromiseState>(PROMISES_PATH);
  }

  switchTo(on: boolean): Observable<PromiseState> {
    return this.http.post<PromiseState>(`${PROMISES_PATH}/${on ? PROMISES_ON_SEGMENT : PROMISES_OFF_SEGMENT}`, {});
  }

  decide(id: string, decision: PromiseDecision): Observable<PromiseState> {
    return this.http.post<PromiseState>(`${PROMISES_PATH}/${id}/${PROMISES_DECISION_SEGMENT}`, { decision });
  }
}
