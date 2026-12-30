// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ActiveItem } from './active-item.interface';
import { CorrectionQuestion } from './correction-question.interface';
import { MemoryContradiction } from './memory-contradiction.interface';
import { MemoryCandidate } from './memory-candidate.interface';
import { MemoryItem } from './memory-item.interface';
import { MemoryDose, RunMemoryState } from '../../constants/memory.constants';

export interface RunMemory {
  state: RunMemoryState;
  activeItems: ActiveItem[];
  offered: MemoryCandidate[];
  stored: MemoryItem[];
  capReached: boolean;
  mayContradict: MemoryContradiction[];
  incomplete: boolean;
  commandDiscarded: boolean;
  checkFailed: boolean;
  selectionCapped: boolean;
  pastedKeywordsSkipped: boolean;
  searchSentenceUsed?: boolean;
  dose?: MemoryDose | null;
  doseCount?: number;
  correction?: CorrectionQuestion | null;
}
