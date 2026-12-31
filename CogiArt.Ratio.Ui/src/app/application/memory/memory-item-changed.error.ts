// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * An entry was not withdrawn, because it reads differently from what the owner has in front of them.
 * @param overview - The memory as it is now
 */
import { MemoryOverview } from '../../domain/models/memory/memory-overview.interface';

export class MemoryItemChangedError extends Error {
  constructor(readonly overview: MemoryOverview) {
    super('The entry was changed meanwhile.');
  }
}
