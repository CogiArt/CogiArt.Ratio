// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isTypedEdit } from './typed-edit.helper';

describe('isTypedEdit', () => {
  it.each([
    ['insertText', 'a', true],
    ['insertCompositionText', 'ka', true],
    ['insertLineBreak', null, true],
    ['deleteContentBackward', null, true],
    ['insertText', null, false],
    ['insertFromPaste', null, false],
    ['insertFromDrop', null, false],
    ['insertReplacementText', 'a', false],
    ['historyUndo', null, false],
    ['', null, false],
  ])('%j with data %j is %s', (inputType, data, typed) => {
    expect(isTypedEdit(new InputEvent('input', { inputType, data }))).toBe(typed);
  });

  it('counts an event without an input type as pasted', () => {
    expect(isTypedEdit(new Event('input'))).toBe(false);
  });
});
