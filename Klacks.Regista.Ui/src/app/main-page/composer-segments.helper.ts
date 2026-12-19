// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The composer's segment rules: which input types count as typed (speech), how a text that arrived another way is split from the
 * owner's words around it, how a pasted block closes the speech before it, and the segments a message is sent with (the open draft
 * last, empty segments dropped). The kind comes from the input event only, never from the text.
 * @param inputType - The input type of an input event
 * @param data - The text the input event reports as inserted, or null
 * @param inserted - The part of the input's text that the change inserted
 * @param previous - The input's text before the change
 * @param next - The input's text after the change
 * @param segments - The closed segments of the message, in order
 * @param speechBefore - The owner's words before a pasted block
 * @param pasted - The pasted text
 * @param draft - The owner's open words in the input
 * @param composition - The owner's words before and after the composition, as they were at compositionstart
 * @param compositionText - The whole composition text an input event reports so far
 */
import { CompositionState } from './composition-state.interface';
import { MessageSegment } from './message-segment.interface';
import {
  COMPOSITION_INPUT_TYPES,
  INSERT_TEXT_INPUT_TYPE,
  LINE_BREAK,
  LINE_BREAK_INPUT_TYPES,
  PASTED,
  SPEECH,
  TYPED_DELETE_PREFIX,
  TYPED_INPUT_TYPES,
} from './run.constants';
import { TextInsertion } from './text-insertion.interface';

export function isTypedInput(inputType: string): boolean {
  return TYPED_INPUT_TYPES.has(inputType) || inputType.startsWith(TYPED_DELETE_PREFIX);
}

export function isTypedChange(inputType: string, data: string | null, inserted: string): boolean {
  if (inputType === INSERT_TEXT_INPUT_TYPE) {
    return data !== null && inserted === data;
  }

  if (LINE_BREAK_INPUT_TYPES.has(inputType)) {
    return inserted === LINE_BREAK;
  }

  if (COMPOSITION_INPUT_TYPES.has(inputType)) {
    return inserted.length === 0 || inserted === data;
  }

  return inputType.startsWith(TYPED_DELETE_PREFIX) && inserted.length === 0;
}

export function compositionValue(composition: CompositionState, compositionText: string): string {
  return composition.before + compositionText + composition.after;
}

export function splitInsertion(previous: string, next: string): TextInsertion {
  let start = 0;
  while (start < previous.length && start < next.length && previous[start] === next[start]) {
    start++;
  }

  let end = 0;
  while (end < previous.length - start && end < next.length - start && previous[previous.length - 1 - end] === next[next.length - 1 - end]) {
    end++;
  }

  return { before: next.slice(0, start), inserted: next.slice(start, next.length - end), after: next.slice(next.length - end) };
}

export function withPasted(segments: readonly MessageSegment[], speechBefore: string, pasted: string): MessageSegment[] {
  const next = [...segments];
  if (speechBefore.trim().length > 0) {
    next.push({ kind: SPEECH, text: speechBefore });
  }

  if (pasted.length > 0) {
    next.push({ kind: PASTED, text: pasted });
  }

  return next;
}

export function messageSegments(segments: readonly MessageSegment[], draft: string): MessageSegment[] {
  return [...segments, { kind: SPEECH, text: draft }].filter((segment) => segment.text.trim().length > 0);
}

export function hasContent(segments: readonly MessageSegment[], draft: string): boolean {
  return messageSegments(segments, draft).length > 0;
}
