// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Application service of Ratio's memory, the HTTP calls of the memory routes: the overview, the owner's decision on a candidate (keep, keep with the owner's own text, reject),
 * changing, withdrawing and deleting an item (a change may carry the owner's kind and keywords), and deleting a rejected candidate. Every change answers with the new overview. The
 * request guard header is added by the app's interceptor.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { CANDIDATES_SEGMENT, DECISION_SEGMENT, ITEMS_SEGMENT, MEMORY_PATH, MemoryDecision, VECTORS_SEGMENT, WITHDRAW_SEGMENT } from '../../domain/constants/memory.constants';
import { MemoryChange } from '../../domain/models/memory/memory-change.interface';
import { MemoryOverview } from '../../domain/models/memory/memory-overview.interface';
import { MemorySearch } from '../../domain/models/memory/memory-search.interface';

@Injectable({ providedIn: 'root' })
export class MemoryService {
  private readonly http = inject(HttpClient);

  overview(): Observable<MemoryOverview> {
    return this.http.get<MemoryOverview>(MEMORY_PATH);
  }

  search(): Observable<MemorySearch> {
    return this.http.get<MemorySearch>(`${MEMORY_PATH}/${VECTORS_SEGMENT}`);
  }

  decide(candidateId: string, decision: MemoryDecision, text: string | null, change: MemoryChange | null = null): Observable<MemoryOverview> {
    return this.http.post<MemoryOverview>(`${MEMORY_PATH}/${CANDIDATES_SEGMENT}/${candidateId}/${DECISION_SEGMENT}`, { decision, text, ...change });
  }

  deleteCandidate(candidateId: string): Observable<MemoryOverview> {
    return this.http.delete<MemoryOverview>(`${MEMORY_PATH}/${CANDIDATES_SEGMENT}/${candidateId}`);
  }

  changeItem(itemId: string, text: string, change: MemoryChange | null = null): Observable<MemoryOverview> {
    return this.http.put<MemoryOverview>(`${MEMORY_PATH}/${ITEMS_SEGMENT}/${itemId}`, { text, ...change });
  }

  withdrawItem(itemId: string): Observable<MemoryOverview> {
    return this.http.post<MemoryOverview>(`${MEMORY_PATH}/${ITEMS_SEGMENT}/${itemId}/${WITHDRAW_SEGMENT}`, {});
  }

  deleteItem(itemId: string): Observable<MemoryOverview> {
    return this.http.delete<MemoryOverview>(`${MEMORY_PATH}/${ITEMS_SEGMENT}/${itemId}`);
  }
}
