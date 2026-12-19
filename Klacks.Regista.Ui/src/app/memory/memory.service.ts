// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Talks to Regista's memory routes: the overview, the owner's decision on a candidate (keep, keep with the owner's own text, reject),
 * changing, withdrawing and deleting an item, and deleting a rejected candidate. Every change answers with the new overview. The
 * request guard header is added by the app's interceptor.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { CANDIDATES_SEGMENT, DECISION_SEGMENT, ITEMS_SEGMENT, MEMORY_PATH, MemoryDecision, WITHDRAW_SEGMENT } from './memory.constants';
import { MemoryOverview } from './memory-overview.interface';

@Injectable({ providedIn: 'root' })
export class MemoryService {
  private readonly http = inject(HttpClient);

  overview(): Observable<MemoryOverview> {
    return this.http.get<MemoryOverview>(MEMORY_PATH);
  }

  decide(candidateId: string, decision: MemoryDecision, text: string | null): Observable<MemoryOverview> {
    return this.http.post<MemoryOverview>(`${MEMORY_PATH}/${CANDIDATES_SEGMENT}/${candidateId}/${DECISION_SEGMENT}`, { decision, text });
  }

  deleteCandidate(candidateId: string): Observable<MemoryOverview> {
    return this.http.delete<MemoryOverview>(`${MEMORY_PATH}/${CANDIDATES_SEGMENT}/${candidateId}`);
  }

  changeItem(itemId: string, text: string): Observable<MemoryOverview> {
    return this.http.put<MemoryOverview>(`${MEMORY_PATH}/${ITEMS_SEGMENT}/${itemId}`, { text });
  }

  withdrawItem(itemId: string): Observable<MemoryOverview> {
    return this.http.post<MemoryOverview>(`${MEMORY_PATH}/${ITEMS_SEGMENT}/${itemId}/${WITHDRAW_SEGMENT}`, {});
  }

  deleteItem(itemId: string): Observable<MemoryOverview> {
    return this.http.delete<MemoryOverview>(`${MEMORY_PATH}/${ITEMS_SEGMENT}/${itemId}`);
  }
}
