// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps for one text editor what isTypedEdit needs to see before an input event: the input type and selection of the beforeinput, and
 * the composition. An input event that no beforeinput of the same type announced counts as pasted, as in the shared bar.
 */
import { TypedEditState } from '../models/memory/typed-edit-state.interface';
import { isTypedEdit } from './typed-edit.helper';

export class TypedEditTracker {
  private announced: string | null = null;
  private selection: TypedEditState['selection'] = null;
  private composition: TypedEditState['composition'] = null;

  reset(): void {
    this.announced = null;
    this.selection = null;
    this.composition = null;
  }

  beforeInput(event: Event): void {
    const { selectionStart, selectionEnd } = event.target as HTMLTextAreaElement;
    this.selection = { start: selectionStart, end: selectionEnd };
    this.announced = (event as InputEvent).inputType;
  }

  compositionStart(event: Event, text: string): void {
    const { selectionStart, selectionEnd } = event.target as HTMLTextAreaElement;
    this.composition = { before: text.slice(0, selectionStart), after: text.slice(selectionEnd) };
  }

  compositionEnd(): void {
    this.composition = null;
  }

  isTyped(event: Event, previous: string, next: string): boolean {
    const { announced, selection } = this;
    this.announced = null;
    this.selection = null;
    return announced === (event as InputEvent).inputType && isTypedEdit(event, previous, next, { selection, composition: this.composition });
  }
}
