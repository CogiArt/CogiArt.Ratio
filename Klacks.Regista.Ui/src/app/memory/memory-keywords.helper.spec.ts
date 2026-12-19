// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isAnchoredKind, joinKeywords, keywordsProblemKey, splitKeywords } from './memory-keywords.helper';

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

  describe('keywordsProblemKey', () => {
    const TOO_MANY = 'regista.memory.keywords.too-many';
    const BAD = 'regista.memory.keywords.bad-keyword';

    it('accepts one to eight keywords of 2 to 40 characters', () => {
      expect(keywordsProblemKey(['Atlas'])).toBeNull();
      expect(keywordsProblemKey(['Atlas', 'Ende März', 'end of March', 'a b', '12', 'x'.repeat(40), 'Spitex Zürich', 'Hetzner'])).toBeNull();
    });

    it('refuses a ninth keyword', () => {
      expect(keywordsProblemKey(Array.from({ length: 9 }, (_, index) => 'word' + index))).toBe(TOO_MANY);
    });

    it('refuses a keyword longer than 40 characters, counted after white space is collapsed', () => {
      expect(keywordsProblemKey(['x'.repeat(41)])).toBe(BAD);
      expect(keywordsProblemKey(['a' + ' '.repeat(50) + 'b'])).toBeNull();
    });

    it('counts characters as the API does, in code points and not in UTF-16 units', () => {
      expect(keywordsProblemKey(['ab' + '😀'.repeat(38)])).toBeNull();
      expect(keywordsProblemKey(['ab' + '😀'.repeat(39)])).toBe(BAD);
      expect(keywordsProblemKey(['𝔸'.repeat(40)])).toBeNull();
      expect(keywordsProblemKey(['𝔸'.repeat(41)])).toBe(BAD);
      expect(keywordsProblemKey(['𝔸'])).toBe(BAD);
      expect(keywordsProblemKey(['𝔸𝔹'])).toBeNull();
    });

    it('refuses a keyword whose tokens hold fewer than 2 characters together', () => {
      expect(keywordsProblemKey(['a'])).toBe(BAD);
      expect(keywordsProblemKey(['-a-'])).toBe(BAD);
      expect(keywordsProblemKey(['a-b'])).toBeNull();
    });

    it('refuses a keyword without a letter, digit or combining mark', () => {
      expect(keywordsProblemKey(['--'])).toBe(BAD);
      expect(keywordsProblemKey(['!?'])).toBe(BAD);
      expect(keywordsProblemKey(['Atlas', '...'])).toBe(BAD);
      expect(keywordsProblemKey(['\u0301\u0301'])).toBeNull();
    });

    it('does not count a duplicate as a problem', () => {
      expect(keywordsProblemKey(['Atlas', 'atlas'])).toBeNull();
    });

    it('reports the count before the shape of a keyword', () => {
      expect(keywordsProblemKey([...Array.from({ length: 8 }, (_, index) => 'word' + index), '!'])).toBe(TOO_MANY);
    });
  });

  it('knows the anchored kinds', () => {
    expect(['Preference', 'Rule', 'Project', 'Decision'].map((kind) => isAnchoredKind(kind as never))).toEqual([false, false, true, true]);
  });
});
