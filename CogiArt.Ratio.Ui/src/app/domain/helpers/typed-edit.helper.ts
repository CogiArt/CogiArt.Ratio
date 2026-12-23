// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether one change of a memory text editor was typed or dictated by the owner, from the input event and the text the change really
 * inserted, never from what the text says (hard rule 6). A mirror of the rules of the shared bar, which the library does not export:
 * what an event reports must be what was inserted, a composition must keep the words around it, a delete must insert nothing, and
 * everything else (paste, drop, replacement, text set without an event, an unknown input type) counts as pasted.
 * @param event - The input event of the text field
 * @param previous - The editor's text before the change
 * @param next - The field's text after the change
 * @param state - The selection before the event and the composition, as far as the editor saw them
 */
import { KcBarOrigin } from '@cogiart/common/bar';
import { TypedEditState } from '../models/memory/typed-edit-state.interface';
import { segmentKindOfOrigin } from './segment-kind-of-origin.helper';

/** The kind of a text the owner only typed: what the bar's mapping gives the origin Typed. */
export const TYPED_EDIT_KIND = segmentKindOfOrigin(KcBarOrigin.TYPED);

const INSERT_TEXT = 'insertText';
const LINE_BREAK = '\n';
const LINE_BREAK_TYPES: ReadonlySet<string> = new Set(['insertLineBreak', 'insertParagraph']);
const COMPOSITION_TYPES: ReadonlySet<string> = new Set(['insertCompositionText', 'insertFromComposition']);
const DELETE_PREFIX = 'delete';

const isHighSurrogate = (code: number) => code >= 0xd800 && code <= 0xdbff;
const isLowSurrogate = (code: number) => code >= 0xdc00 && code <= 0xdfff;
const splitsCharacter = (text: string, at: number) =>
  at > 0 && at < text.length && isHighSurrogate(text.charCodeAt(at - 1)) && isLowSurrogate(text.charCodeAt(at));

function insertedPart(previous: string, next: string): string {
  let start = 0;
  while (start < previous.length && start < next.length && previous[start] === next[start]) {
    start++;
  }
  if (splitsCharacter(previous, start) || splitsCharacter(next, start)) {
    start--;
  }

  let end = 0;
  while (end < previous.length - start && end < next.length - start && previous[previous.length - 1 - end] === next[next.length - 1 - end]) {
    end++;
  }
  if (end > 0 && (splitsCharacter(previous, previous.length - end) || splitsCharacter(next, next.length - end))) {
    end--;
  }

  return next.slice(start, next.length - end);
}

export function isTypedEdit(event: Event, previous: string, next: string, state: TypedEditState = {}): boolean {
  const { inputType = '', data = null } = event as InputEvent;
  const { selection, composition } = state;
  if (COMPOSITION_TYPES.has(inputType) && composition) {
    return next === composition.before + (data ?? '') + composition.after;
  }

  if (inputType === INSERT_TEXT) {
    if (data === null) {
      return false;
    }

    return selection ? next === previous.slice(0, selection.start) + data + previous.slice(selection.end) : insertedPart(previous, next) === data;
  }

  const inserted = insertedPart(previous, next);
  if (LINE_BREAK_TYPES.has(inputType)) {
    return inserted === LINE_BREAK;
  }

  if (COMPOSITION_TYPES.has(inputType)) {
    return inserted === '' || inserted === data;
  }

  return inputType.startsWith(DELETE_PREFIX) && inserted === '';
}
