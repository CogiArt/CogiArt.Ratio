// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Memory values for specs, shaped like the API's JSON: a waiting candidate (English text, the owner's German sentence), an active item
 * stored by command, an anchored (project) candidate and item with their keywords, an item that was active in a run, and an overview
 * holding given items and candidates with the counts per kind (one entry per kind).
 * @param changes - Fields that differ from the default
 */
import { ActiveItem } from '../domain/models/memory/active-item.interface';
import { MemoryCandidate } from '../domain/models/memory/memory-candidate.interface';
import { MemoryItem } from '../domain/models/memory/memory-item.interface';
import { MemoryKindCounts } from '../domain/models/memory/memory-kind-counts.interface';
import { MemoryOverview } from '../domain/models/memory/memory-overview.interface';
import { MEMORY_KINDS, MemoryKind } from '../domain/constants/memory.constants';

export const CANDIDATE_ID = '33333333-3333-3333-3333-333333333333';
export const ITEM_ID = '44444444-4444-4444-4444-444444444444';

export function memoryCandidate(changes: Partial<MemoryCandidate> = {}): MemoryCandidate {
  return {
    id: CANDIDATE_ID,
    kind: 'Preference',
    proposedText: 'Keep answers short.',
    originQuote: 'Antworte immer kurz.',
    keywords: [],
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
    keywords: [],
    origin: 'OwnerCommand',
    status: 'Active',
    createdUtc: '2026-12-19T10:00:00Z',
    changedUtc: '2026-12-19T10:00:00Z',
    reviewUtc: '2027-06-17T10:00:00Z',
    supersededById: null,
    supersededByText: null,
    ...changes,
  };
}

export function memoryOverview(items: MemoryItem[] = [], candidates: MemoryCandidate[] = [], expired: MemoryCandidate[] = []): MemoryOverview {
  return { items, candidates, expired, counts: { proposed: candidates.length, kept: 0, rejected: 0, expired: expired.length }, countsByKind: kindCounts(), countsByDose: [] };
}

export function anchoredCandidate(changes: Partial<MemoryCandidate> = {}): MemoryCandidate {
  return memoryCandidate({
    kind: 'Project',
    proposedText: 'Project Atlas is due at the end of March.',
    originQuote: 'Projekt Atlas muss Ende März fertig sein.',
    keywords: ['Atlas', 'Ende März', 'end of March'],
    ...changes,
  });
}

export function anchoredItem(changes: Partial<MemoryItem> = {}): MemoryItem {
  return memoryItem({
    kind: 'Decision',
    text: 'Hosting stays with Hetzner.',
    originQuote: 'Das Hosting bleibt bei Hetzner.',
    keywords: ['Hosting', 'Hetzner'],
    ...changes,
  });
}

export function activeItem(changes: Partial<ActiveItem> = {}): ActiveItem {
  return { id: 'a', text: 'Keep answers short.', originQuote: 'Antworte immer kurz.', kind: 'Preference', matchedKeywords: [], byMeaning: false, ...changes };
}

export function kindCounts(changes: Partial<Record<MemoryKind, Partial<MemoryKindCounts>>> = {}): MemoryKindCounts[] {
  return MEMORY_KINDS.map((kind) => ({ kind, proposed: 0, kept: 0, rejected: 0, expired: 0, ...changes[kind] }));
}
