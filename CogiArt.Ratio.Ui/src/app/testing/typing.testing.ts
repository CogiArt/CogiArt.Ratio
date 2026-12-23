// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Types into a text field as a person does who has selected all of it: the events a browser sends, with data that is what gets inserted.
 * @param field - The text field
 * @param text - The text the person types
 */
export function typeInto(field: HTMLTextAreaElement, text: string): void {
  const typed = { inputType: 'insertText', data: text };
  field.setSelectionRange(0, field.value.length);
  field.dispatchEvent(new InputEvent('beforeinput', typed));
  field.value = text;
  field.dispatchEvent(new InputEvent('input', typed));
}
