// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface MemoryContradiction {
  storedItemId: string;
  oldItemId: string;
  oldText: string;
  oldQuote?: string;
}
