// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Answers the look at the memory before an entry is withdrawn and gives the withdrawal itself.
 * @param itemId - The entry to be withdrawn
 * @param stored - What the memory holds at that moment; the entry is missing by default, which stops nothing
 */
import { HttpTestingController, TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MemoryItem } from '../domain/models/memory/memory-item.interface';
import { memoryOverview } from './memory-fixtures.testing';

export function expectWithdraw(itemId: string, stored: MemoryItem[] = []): TestRequest {
  const controller = TestBed.inject(HttpTestingController);
  controller.expectOne('/api/memory').flush(memoryOverview(stored));
  return controller.expectOne(`/api/memory/items/${itemId}/withdraw`);
}
