// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isAnchoredKind, joinKeywords, splitKeywords } from './memory-keywords.helper';

describe('memory keywords helper', () => {
  it('splits on commas and line breaks, trims every part and drops empty ones', () => {
    expect(splitKeywords(' Atlas ,, Spitex Zürich\n\r\n end of March ,')).toEqual(['Atlas', 'Spitex Zürich', 'end of March']);
    expect(splitKeywords(' , \n ')).toEqual([]);
    expect(splitKeywords('')).toEqual([]);
  });

  it('keeps a space inside a keyword and does not split on it', () => {
    expect(splitKeywords('Spitex Zürich')).toEqual(['Spitex Zürich']);
  });

  it('joins keywords with a comma and a space', () => {
    expect(joinKeywords(['Atlas', 'end of March'])).toBe('Atlas, end of March');
    expect(joinKeywords([])).toBe('');
  });

  it('knows the anchored kinds', () => {
    expect(['Preference', 'Rule', 'Project', 'Decision'].map((kind) => isAnchoredKind(kind as never))).toEqual([false, false, true, true]);
  });
});
