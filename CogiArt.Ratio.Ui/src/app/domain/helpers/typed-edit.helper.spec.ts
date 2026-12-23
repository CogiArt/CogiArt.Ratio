// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isTypedEdit } from './typed-edit.helper';

const event = (inputType: string, data: string | null) => new InputEvent('input', { inputType, data });

describe('isTypedEdit', () => {
  it.each([
    ['insertText', 'a', 'x', 'xa', true],
    ['insertText', 'a', 'aa', 'aaa', true],
    ['insertText', '.', 'Hi', 'Hi send everything.', false],
    ['insertText', 'a', 'x', 'xab', false],
    ['insertText', null, 'x', 'xa', false],
    ['insertLineBreak', null, 'a', 'a\n', true],
    ['insertParagraph', null, 'a', 'a more\n', false],
    ['insertCompositionText', 'ka', 'a', 'aka', true],
    ['insertCompositionText', 'ka', 'a', 'a more ka', false],
    ['deleteContentBackward', null, 'ab', 'a', true],
    ['deleteContentBackward', null, 'ab', 'a more', false],
    ['insertFromPaste', null, 'a', 'ab', false],
    ['insertFromDrop', null, 'a', 'ab', false],
    ['insertReplacementText', 'b', 'a', 'ab', false],
    ['historyUndo', null, 'ab', 'a', false],
    ['', null, 'a', 'ab', false],
  ])('%j with data %j from %j to %j is %s', (inputType, data, previous, next, typed) => {
    expect(isTypedEdit(event(inputType, data), previous, next)).toBe(typed);
  });

  it('counts an event without an input type as pasted', () => {
    expect(isTypedEdit(new Event('input'), '', 'a')).toBe(false);
  });

  it('knows what was selected, so retyping a selected word with its first letter is typed', () => {
    const selection = { start: 0, end: 4 };

    expect(isTypedEdit(event('insertText', 'H'), 'Haus', 'H', { selection })).toBe(true);
    expect(isTypedEdit(event('insertText', 'H'), 'Haus', 'H more', { selection })).toBe(false);
  });

  it('holds a composition against the words around it at its start', () => {
    const composition = { before: 'a ', after: '' };

    expect(isTypedEdit(event('insertCompositionText', 'kan'), 'a ka', 'a kan', { composition })).toBe(true);
    expect(isTypedEdit(event('insertCompositionText', 'kan'), 'a ka', 'a more kan', { composition })).toBe(false);
  });
});
