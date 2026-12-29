// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The note of a memory card under a run about what can go to the AI provider: for a project or decision it also names the owner's
 * sentence, which goes along with those two kinds.
 * @param kinds - The kinds the card stands for
 */
import { MemoryKind } from '../../../domain/constants/memory.constants';
import { isAnchoredKind } from '../../../domain/helpers/memory-keywords.helper';

export function goesAlongKey(kinds: readonly MemoryKind[]): string {
  return kinds.some(isAnchoredKind) ? 'ratio.memory.goes-along-quote' : 'ratio.memory.goes-along';
}
