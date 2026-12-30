// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What would be lost on leaving a page and is not reported by the library's cards themselves. UNSAVED_MARKER_SELECTOR matches whenever
 * one of these elements exists: an editor of the memory page, a guess the owner edited (its matter field alone is always there), an open dialog (it would float over the next page), the form that asks
 * for the password again, and new recovery codes that are still on the way (the old ones are already void).
 */
export const UNSAVED_MARKER_SELECTOR = [
  'ratio-memory-page textarea:not(.ratio-guess-matter, .ratio-habit-text, .ratio-habit-keywords)',
  'ratio-memory-page .ratio-guess-dirty',
  'ratio-memory-page .ratio-habit-dirty',
  'ngb-modal-window',
  'kc-step-up-form',
  '#kc-totp-renew:disabled',
].join(', ');
