// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Puts the candidates one memory pass made of one and the same sentence together, so the owner is asked once. A candidate that needs
 * more than a yes (no text, keywords missing), that replaces an item or that comes from pasted text stays alone. The key of a card is
 * the sentence and pass it asks about, or the id of a candidate that stays alone.
 * @param candidates - The offered candidates, in the order they are shown
 */
import { MemoryCandidate } from '../models/memory/memory-candidate.interface';
import { ORIGIN_PASTED } from '../constants/memory.constants';
import { isAnchoredKind } from './memory-keywords.helper';

const takesOneAnswer = (candidate: MemoryCandidate): boolean =>
  candidate.origin !== ORIGIN_PASTED &&
  candidate.proposedText.trim().length > 0 &&
  candidate.replacesItemId === null &&
  !(isAnchoredKind(candidate.kind) && candidate.keywords.length === 0);

export const cardKey = ([first]: readonly MemoryCandidate[]): string => (takesOneAnswer(first) ? `${first.createdUtc} ${first.originQuote}` : first.id);

export function groupBySentence(candidates: readonly MemoryCandidate[]): MemoryCandidate[][] {
  const groups: MemoryCandidate[][] = [];
  for (const candidate of candidates) {
    const group = groups.find(
      ([first]) => takesOneAnswer(first) && takesOneAnswer(candidate) && first.originQuote === candidate.originQuote && first.createdUtc === candidate.createdUtc,
    );
    if (group) group.push(candidate);
    else groups.push([candidate]);
  }
  return groups;
}
