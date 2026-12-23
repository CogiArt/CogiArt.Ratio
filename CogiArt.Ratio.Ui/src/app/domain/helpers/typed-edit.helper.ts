// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether one change of a memory text editor was typed or dictated by the owner, from the input event only, never from the text
 * (hard rule 6): everything else (paste, drop, replacement, a change without a known input type) counts as pasted.
 * @param event - The input event of the text field
 */
import { KcBarOrigin } from '@cogiart/common/bar';
import { segmentKindOfOrigin } from './segment-kind-of-origin.helper';

/** The kind of a text the owner only typed: what the bar's mapping gives the origin Typed. */
export const TYPED_EDIT_KIND = segmentKindOfOrigin(KcBarOrigin.TYPED);

const TYPED_INPUT_TYPES: ReadonlySet<string> = new Set(['insertCompositionText', 'insertFromComposition', 'insertLineBreak', 'insertParagraph']);
const INSERT_TEXT = 'insertText';
const DELETE_PREFIX = 'delete';

export function isTypedEdit(event: Event): boolean {
  const { inputType, data } = event as InputEvent;
  if (inputType === INSERT_TEXT) {
    return typeof data === 'string';
  }

  return TYPED_INPUT_TYPES.has(inputType) || (inputType?.startsWith(DELETE_PREFIX) ?? false);
}
