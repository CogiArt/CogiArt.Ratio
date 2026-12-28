// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MemoryItemOrigin, MemoryItemStatus, MemoryKind } from '../../constants/memory.constants';

export interface MemoryItem {
  id: string;
  kind: MemoryKind;
  text: string;
  originQuote: string;
  keywords: string[];
  origin: MemoryItemOrigin;
  status: MemoryItemStatus;
  createdUtc: string;
  changedUtc: string;
  reviewUtc: string;
  supersededById: string | null;
  supersededByText: string | null;
  isFact?: boolean;
}
