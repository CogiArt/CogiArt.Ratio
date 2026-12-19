// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keyword helpers of the memory cards: splitKeywords turns the owner's field (comma or line separated) into trimmed, non-empty keywords
 * (the API cleans them further), joinKeywords writes keywords back into the field or one line, isAnchoredKind tells a kind that is
 * selected by keywords (project, decision) from an always-on one.
 * @param raw - The text of the keyword field
 * @param keywords - The keywords to write as one line
 * @param kind - The kind to test
 */
import { ANCHORED_KINDS, KEYWORD_JOINER, KEYWORD_SEPARATOR_PATTERN, MemoryKind } from './memory.constants';

export function splitKeywords(raw: string): string[] {
  return raw
    .split(KEYWORD_SEPARATOR_PATTERN)
    .map((part) => part.trim())
    .filter((part) => part.length > 0);
}

export function joinKeywords(keywords: readonly string[]): string {
  return keywords.join(KEYWORD_JOINER);
}

export function isAnchoredKind(kind: MemoryKind): boolean {
  return ANCHORED_KINDS.includes(kind);
}
