// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Application service of Ratio's memory: the overview, the owner's decision on a candidate (keep, keep with the owner's own text,
 * reject), changing, withdrawing and deleting an item and deleting a rejected candidate. Every change answers with the new overview.
 */
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { MemoryDecision } from '../../domain/constants/memory.constants';
import { MemoryChange } from '../../domain/models/memory/memory-change.interface';
import { MemoryOverview } from '../../domain/models/memory/memory-overview.interface';
import { DataMemoryService } from '../../infrastructure/api/data-memory.service';

@Injectable({ providedIn: 'root' })
export class MemoryService {
  private readonly api = inject(DataMemoryService);

  overview(): Observable<MemoryOverview> {
    return this.api.overview();
  }

  decide(candidateId: string, decision: MemoryDecision, text: string | null, change: MemoryChange | null = null): Observable<MemoryOverview> {
    return this.api.decide(candidateId, decision, text, change);
  }

  deleteCandidate(candidateId: string): Observable<MemoryOverview> {
    return this.api.deleteCandidate(candidateId);
  }

  changeItem(itemId: string, text: string, change: MemoryChange | null = null): Observable<MemoryOverview> {
    return this.api.changeItem(itemId, text, change);
  }

  withdrawItem(itemId: string): Observable<MemoryOverview> {
    return this.api.withdrawItem(itemId);
  }

  deleteItem(itemId: string): Observable<MemoryOverview> {
    return this.api.deleteItem(itemId);
  }
}
