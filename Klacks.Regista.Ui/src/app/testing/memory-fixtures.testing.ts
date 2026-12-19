// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Memory values for specs: a waiting candidate (English text, the owner's German sentence), an active item stored by command, and an
 * overview holding given items and candidates.
 * @param changes - Fields that differ from the default
 */
import { MemoryCandidate } from '../memory/memory-candidate.interface';
import { MemoryItem } from '../memory/memory-item.interface';
import { MemoryOverview } from '../memory/memory-overview.interface';

export const CANDIDATE_ID = '33333333-3333-3333-3333-333333333333';
export const ITEM_ID = '44444444-4444-4444-4444-444444444444';

export function memoryCandidate(changes: Partial<MemoryCandidate> = {}): MemoryCandidate {
  return {
    id: CANDIDATE_ID,
    kind: 'Preference',
    proposedText: 'Keep answers short.',
    originQuote: 'Antworte immer kurz.',
    origin: 'Proposed',
    status: 'Waiting',
    replacesItemId: null,
    replacesText: null,
    createdUtc: '2026-12-19T10:00:00Z',
    expiresUtc: '2027-03-19T10:00:00Z',
    ...changes,
  };
}

export function memoryItem(changes: Partial<MemoryItem> = {}): MemoryItem {
  return {
    id: ITEM_ID,
    kind: 'Rule',
    text: 'Address customers formally.',
    originQuote: 'Kunden immer per Sie.',
    origin: 'OwnerCommand',
    status: 'Active',
    createdUtc: '2026-12-19T10:00:00Z',
    changedUtc: '2026-12-19T10:00:00Z',
    reviewUtc: '2027-06-17T10:00:00Z',
    ...changes,
  };
}

export function memoryOverview(items: MemoryItem[] = [], candidates: MemoryCandidate[] = [], expired: MemoryCandidate[] = []): MemoryOverview {
  return { items, candidates, expired, counts: { proposed: candidates.length, kept: 0, rejected: 0, expired: expired.length } };
}
