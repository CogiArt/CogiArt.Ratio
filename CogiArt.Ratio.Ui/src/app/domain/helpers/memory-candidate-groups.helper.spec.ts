// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { anchoredCandidate, memoryCandidate } from '../../testing/memory-fixtures.testing';
import { MemoryCandidate } from '../models/memory/memory-candidate.interface';
import { groupBySentence } from './memory-candidate-groups.helper';

describe('groupBySentence', () => {
  const QUOTE = 'Antworte immer kurz.';
  const plain = memoryCandidate({ id: 'plain' });
  const ids = (candidates: MemoryCandidate[]) => groupBySentence(candidates).map((group) => group.map((candidate) => candidate.id));

  it('puts the candidates of one sentence together, also with another between them, and keeps the order', () => {
    const other = memoryCandidate({ id: 'other', originQuote: 'Etwas anderes.' });
    const anchored = anchoredCandidate({ id: 'anchored', originQuote: QUOTE });

    expect(ids([plain, other, anchored])).toEqual([['plain', 'anchored'], ['other']]);
  });

  it.each([
    ['comes from pasted text', memoryCandidate({ id: 'alone', origin: 'PastedByCommand' })],
    ['replaces an item', memoryCandidate({ id: 'alone', replacesItemId: 'item' })],
    ['still needs keywords', anchoredCandidate({ id: 'alone', originQuote: QUOTE, keywords: [] })],
    ['has no text', memoryCandidate({ id: 'alone', proposedText: ' ' })],
    ['was made by another pass', memoryCandidate({ id: 'alone', createdUtc: '2026-12-20T10:00:00Z' })],
  ])('leaves a candidate alone that %s, first or second', (_, alone) => {
    expect(ids([plain, alone])).toEqual([['plain'], ['alone']]);
    expect(ids([alone, plain])).toEqual([['alone'], ['plain']]);
  });
});
