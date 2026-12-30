// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The question after a changed draft: the route, the owner's three answers and the words in front of a rule per kind of text.
 */
export const CORRECTIONS_SEGMENT = 'corrections';
export const REMEMBER = 'Remember';
export const CHANGE_RULE = 'ChangeRule';
export const ONLY_THIS_TIME = 'OnlyThisTime';
export type CorrectionAnswerKind = typeof REMEMBER | typeof CHANGE_RULE | typeof ONLY_THIS_TIME;

export type DraftTemplateKind = 'Offer' | 'Letter' | 'Slides' | 'Sheet';

export const TEMPLATE_RULE_KEYS: Readonly<Record<DraftTemplateKind, string>> = {
  Offer: 'ratio.correction.for-offer',
  Letter: 'ratio.correction.for-letter',
  Slides: 'ratio.correction.for-slides',
  Sheet: 'ratio.correction.for-sheet',
};
