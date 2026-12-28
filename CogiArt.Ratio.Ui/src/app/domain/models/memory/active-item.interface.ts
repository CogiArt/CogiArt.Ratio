// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MemoryKind } from '../../constants/memory.constants';

export interface ActiveItem {
  id: string;
  text: string;
  originQuote: string;
  kind: MemoryKind;
  matchedKeywords: string[];
  byMeaning: boolean;
  isFact?: boolean;
}
