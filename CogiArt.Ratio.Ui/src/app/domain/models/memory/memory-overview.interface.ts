// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MemoryCandidate } from './memory-candidate.interface';
import { MemoryCounts } from './memory-counts.interface';
import { MemoryDoseCounts } from './memory-dose-counts.interface';
import { MemoryKindCounts } from './memory-kind-counts.interface';
import { MemoryItem } from './memory-item.interface';

export interface MemoryOverview {
  items: MemoryItem[];
  candidates: MemoryCandidate[];
  counts: MemoryCounts;
  expired: MemoryCandidate[];
  countsByKind: MemoryKindCounts[];
  countsByDose: MemoryDoseCounts[];
}
