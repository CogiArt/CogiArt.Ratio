// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HEARD_SEGMENT_MARK } from '../../constants/heard.constants';
import { MemoryCandidateOrigin, MemoryCandidateStatus, MemoryKind } from '../../constants/memory.constants';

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
  isFact?: boolean;
  replacesQuote?: string | null;
  createdUtc: string;
  expiresUtc: string;
  conversationId?: string;
  [HEARD_SEGMENT_MARK]?: boolean;
}
