// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps for one text editor what isTypedEdit needs to see before an input event: the selection and the composition.
 */
import { TypedEditState } from '../models/memory/typed-edit-state.interface';
import { isTypedEdit } from './typed-edit.helper';

export class TypedEditTracker {
  private selection: TypedEditState['selection'] = null;
  private composition: TypedEditState['composition'] = null;

  reset(): void {
    this.selection = null;
    this.composition = null;
  }

  beforeInput(event: Event): void {
    const { selectionStart, selectionEnd } = event.target as HTMLTextAreaElement;
    this.selection = { start: selectionStart, end: selectionEnd };
  }

  compositionStart(event: Event, text: string): void {
    const { selectionStart, selectionEnd } = event.target as HTMLTextAreaElement;
    this.composition = { before: text.slice(0, selectionStart), after: text.slice(selectionEnd) };
  }

  compositionEnd(): void {
    this.composition = null;
  }

  isTyped(event: Event, previous: string, next: string): boolean {
    const selection = this.selection;
    this.selection = null;
    return isTypedEdit(event, previous, next, { selection, composition: this.composition });
  }
}
