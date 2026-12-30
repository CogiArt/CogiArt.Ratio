// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The HTTP calls of the promises: the state with its lines, switching the daily search and the offers of help on and off, the owner's
 * click on a line, today's offer and the no to it (a yes is the run that asks for help). Every call but the offer answers the new state.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import {
  PromiseDecision,
  PROMISES_DECISION_SEGMENT,
  PROMISES_OFF_SEGMENT,
  PROMISES_OFFER_SEGMENT,
  PROMISES_OFFERS_SEGMENT,
  PROMISES_ON_SEGMENT,
  PROMISES_PATH,
  OFFER_NO,
} from '../../domain/constants/promise.constants';
import { PromiseOffer } from '../../domain/models/promises/promise-offer.interface';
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

  switchOffersTo(on: boolean): Observable<PromiseState> {
    const segment = on ? PROMISES_ON_SEGMENT : PROMISES_OFF_SEGMENT;
    return this.http.post<PromiseState>(`${PROMISES_PATH}/${PROMISES_OFFERS_SEGMENT}/${segment}`, {});
  }

  offer(): Observable<PromiseOffer | null> {
    return this.http
      .post<{ offer: PromiseOffer | null }>(`${PROMISES_PATH}/${PROMISES_OFFER_SEGMENT}`, {})
      .pipe(map((result) => result.offer));
  }

  declineOffer(id: string): Observable<PromiseState> {
    return this.http.post<PromiseState>(`${PROMISES_PATH}/${id}/${PROMISES_OFFER_SEGMENT}`, { answer: OFFER_NO });
  }

  decide(id: string, decision: PromiseDecision): Observable<PromiseState> {
    return this.http.post<PromiseState>(`${PROMISES_PATH}/${id}/${PROMISES_DECISION_SEGMENT}`, { decision });
  }
}
