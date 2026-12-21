// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MemoryCandidateOrigin, MemoryCandidateStatus, MemoryKind } from './memory.constants';

export interface MemoryCandidate {
  id: string;
  kind: MemoryKind;
  proposedText: string;
  originQuote: string;
  keywords: string[];
  origin: MemoryCandidateOrigin;
  status: MemoryCandidateStatus;
  replacesItemId: string | null;
  replacesText: string | null;
  createdUtc: string;
  expiresUtc: string;
}
