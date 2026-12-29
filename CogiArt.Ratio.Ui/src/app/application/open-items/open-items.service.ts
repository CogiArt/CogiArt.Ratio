// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The HTTP calls of the list "Still open": the list, and the owner's click on a line, which answers with the new list. The request
 * guard header is added by the app's interceptor.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { OPEN_ITEMS_DECISION_SEGMENT, OPEN_ITEMS_PATH, OpenItemDecision } from '../../domain/constants/open-items.constants';
import { OpenItems } from '../../domain/models/open-items/open-items.interface';

@Injectable({ providedIn: 'root' })
export class OpenItemsService {
  private readonly http = inject(HttpClient);

  read(): Observable<OpenItems> {
    return this.http.get<OpenItems>(OPEN_ITEMS_PATH);
  }

  decide(id: string, decision: OpenItemDecision): Observable<OpenItems> {
    return this.http.post<OpenItems>(`${OPEN_ITEMS_PATH}/${id}/${OPEN_ITEMS_DECISION_SEGMENT}`, { decision });
  }
}
