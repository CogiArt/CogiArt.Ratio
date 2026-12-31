// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The share of kept proposals among those that came to an end, in whole percent; null while none did. A waiting proposal says nothing yet.
 * @param counts - How many proposals were kept, rejected and expired
 */
import { PERCENT } from '../constants/memory.constants';
import { MemoryCounts } from '../models/memory/memory-counts.interface';

export function keptShare({ kept, rejected, expired }: Omit<MemoryCounts, 'proposed'>): number | null {
  const closed = kept + rejected + expired;
  return closed > 0 ? Math.round((kept / closed) * PERCENT) : null;
}
