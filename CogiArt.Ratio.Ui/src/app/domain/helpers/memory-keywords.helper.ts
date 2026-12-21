// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keyword helpers of the memory cards: splitKeywords turns the owner's field (comma or line separated) into trimmed, non-empty keywords
 * (the API cleans them further), joinKeywords writes keywords back into the field or one line, isAnchoredKind tells a kind that is
 * selected by keywords (project, decision) from an always-on one, keywordsProblemKey names the limit the keywords break (at most eight; each
 * keyword at least two characters in its word tokens together and at most forty in all, counted in code points, with at least one letter,
 * decimal digit or combining mark), or null. It mirrors the API's MemoryKeywords.Clean, which drops a violating keyword silently; known differences: the
 * API's white-space class and lower-casing are .NET's, here JavaScript's, so an exotic character at the border can count differently, and a
 * duplicate is not a problem here (the API merges it).
 * @param raw - The text of the keyword field
 * @param keywords - The keywords to write as one line, or to check against the limits
 * @param kind - The kind to test
 */
import { ANCHORED_KINDS, KEYWORD_JOINER, KEYWORD_MAX_CHARS, KEYWORD_MIN_CHARS, KEYWORD_SEPARATOR_PATTERN, KEYWORD_SPACE, KEYWORD_WHITESPACE_PATTERN, KEYWORD_WORD_CHAR_PATTERN, KEYWORDS_BAD_KEYWORD_KEY, KEYWORDS_MAX_PER_ITEM, KEYWORDS_TOO_MANY_KEY, MemoryKind } from '../constants/memory.constants';

export function splitKeywords(raw: string): string[] {
  return raw
    .split(KEYWORD_SEPARATOR_PATTERN)
    .map((part) => part.trim())
    .filter((part) => part.length > 0);
}

export function joinKeywords(keywords: readonly string[]): string {
  return keywords.join(KEYWORD_JOINER);
}

export function keywordsProblemKey(keywords: readonly string[]): string | null {
  if (keywords.length > KEYWORDS_MAX_PER_ITEM) {
    return KEYWORDS_TOO_MANY_KEY;
  }

  return keywords.every(isUsableKeyword) ? null : KEYWORDS_BAD_KEYWORD_KEY;
}

export function isAnchoredKind(kind: MemoryKind): boolean {
  return ANCHORED_KINDS.includes(kind);
}

function isUsableKeyword(keyword: string): boolean {
  const normalized = keyword.replace(KEYWORD_WHITESPACE_PATTERN, KEYWORD_SPACE).trim();
  const tokenChars = wordTokens(normalized).reduce((sum, token) => sum + runeCount(token), 0);
  return tokenChars >= KEYWORD_MIN_CHARS && runeCount(normalized) <= KEYWORD_MAX_CHARS;
}

function wordTokens(text: string): string[] {
  const tokens: string[] = [];
  let current = '';
  for (const rune of text.normalize('NFKC').toLowerCase()) {
    if (KEYWORD_WORD_CHAR_PATTERN.test(rune)) {
      current += rune;
    } else if (current.length > 0) {
      tokens.push(current);
      current = '';
    }
  }

  return current.length > 0 ? [...tokens, current] : tokens;
}

function runeCount(text: string): number {
  return Array.from(text).length;
}
