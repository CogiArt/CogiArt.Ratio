// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The start of a long text for a view that offers the rest on request: at most the given lines and characters, never half a
 * character, and how many characters are left out, so nothing is shortened without saying so.
 * @param text - The whole text
 * @param maxLines - The most lines shown
 * @param maxChars - The most characters (code points) shown
 */
export function previewOf(text: string, maxLines: number, maxChars: number): { shown: string; hidden: number } {
  const all = Array.from(text);
  const shown = Array.from(text.split('\n').slice(0, maxLines).join('\n')).slice(0, maxChars);
  return { shown: shown.join(''), hidden: all.length - shown.length };
}
