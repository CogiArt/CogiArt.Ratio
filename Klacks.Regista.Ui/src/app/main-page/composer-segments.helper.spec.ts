// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RequestSegment } from './request-segment.interface';
import { hasContent, isTypedInput, messageSegments, splitInsertion, withPasted } from './composer-segments.helper';

describe('composer segments', () => {
  it.each([
    'insertText',
    'insertCompositionText',
    'insertFromComposition',
    'insertLineBreak',
    'insertParagraph',
    'deleteContentBackward',
    'deleteCompositionText',
    'deleteByComposition',
  ])('counts %s as typed', (inputType) => {
    expect(isTypedInput(inputType)).toBe(true);
  });

  it.each([
    'insertFromPaste',
    'insertFromDrop',
    'insertReplacementText',
    'insertFromYank',
    'insertFromPasteAsQuotation',
    'historyUndo',
    'historyRedo',
    '',
  ])(
    'counts %s as pasted',
    (inputType) => {
      expect(isTypedInput(inputType)).toBe(false);
    },
  );

  it('finds the inserted part between the unchanged start and end', () => {
    expect(splitInsertion('Hello world', 'Hello big world')).toEqual({ before: 'Hello ', inserted: 'big ', after: 'world' });
    expect(splitInsertion('', 'Autofilled')).toEqual({ before: '', inserted: 'Autofilled', after: '' });
    expect(splitInsertion('Hello', 'Hell')).toEqual({ before: 'Hell', inserted: '', after: '' });
  });

  it('closes the speech before a pasted block and keeps the order', () => {
    const segments = withPasted([{ kind: 'Pasted', text: 'A' }], 'Look: ', 'B');

    expect(segments).toEqual([
      { kind: 'Pasted', text: 'A' },
      { kind: 'Speech', text: 'Look: ' },
      { kind: 'Pasted', text: 'B' },
    ]);
    expect(withPasted([], '   ', 'B')).toEqual([{ kind: 'Pasted', text: 'B' }]);
  });

  it('adds the open draft as the last speech segment and drops empty ones', () => {
    expect(messageSegments([{ kind: 'Pasted', text: 'A' }], 'Thanks')).toEqual([
      { kind: 'Pasted', text: 'A' },
      { kind: 'Speech', text: 'Thanks' },
    ]);
    expect(messageSegments([{ kind: 'Pasted', text: ' ' }], '  ')).toEqual([]);
    expect(hasContent([], ' ')).toBe(false);
    expect(hasContent([{ kind: 'Pasted', text: 'x' }], '')).toBe(true);
  });

  it('builds only speech and pasted segments for the request and the request type refuses unclassified', () => {
    // @ts-expect-error the request type has no Unclassified kind
    const refused: RequestSegment = { kind: 'Unclassified', text: 'x' };
    expect(refused.text).toBe('x');

    const built: RequestSegment[] = messageSegments(withPasted([], 'Look: ', 'B'), 'Thanks');
    expect(built.length).toBe(3);
    expect(built.every((segment) => segment.kind === 'Speech' || segment.kind === 'Pasted')).toBe(true);
  });
});
