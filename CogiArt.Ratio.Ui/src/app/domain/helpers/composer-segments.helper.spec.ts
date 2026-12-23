// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarOrigin, KcBarRun } from '@cogiart/common/bar';
import { RequestSegment } from '../models/runs/request-segment.interface';
import { hasContent, messageSegments, liveRunsBefore, withForeign } from './composer-segments.helper';

function run(origin: KcBarOrigin, text: string): KcBarRun {
  return { origin, text };
}

describe('composer segments', () => {
  it('keeps the kind of the owner words before a foreign block and puts the block after them', () => {
    const before = [run('Typed', 'Hello '), run('Foreign', 'PREF')];

    expect(withForeign([{ kind: 'Pasted', text: 'A' }], before, 'B')).toEqual([
      { kind: 'Pasted', text: 'A' },
      { kind: 'Speech', text: 'Hello ' },
      { kind: 'Pasted', text: 'PREF' },
      { kind: 'Pasted', text: 'B' },
    ]);
    expect(withForeign([], [run('Typed', '   ')], 'B')).toEqual([{ kind: 'Pasted', text: 'B' }]);
  });

  it('takes the runs before the caret from the live runs and counts a text they do not match as foreign', () => {
    const live = [run('Typed', 'Hello '), run('Foreign', 'PREFILL')];

    expect(liveRunsBefore(live, 'Hello PREF')).toEqual([run('Typed', 'Hello '), run('Foreign', 'PREF')]);
    expect(liveRunsBefore([run('Typed', 'abc')], 'xyz')).toEqual([run('Foreign', 'xyz')]);
    expect(liveRunsBefore([], '')).toEqual([]);
  });

  it('never cuts a character in half, and takes nothing from the next run for the half left out', () => {
    const live = [run('Typed', 'a\u{1F600}'), run('Foreign', 'xyz')];

    expect(liveRunsBefore(live, 'a\uD83D')).toEqual([run('Typed', 'a')]);
  });

  it('adds the runs of the open draft after the closed segments, the kind from the origin only', () => {
    expect(messageSegments([{ kind: 'Pasted', text: 'A' }], [run('Typed', 'Thanks')])).toEqual([
      { kind: 'Pasted', text: 'A' },
      { kind: 'Speech', text: 'Thanks' },
    ]);
    expect(messageSegments([], [run('Dictated', 'Call'), run('Foreign', 'SECRET'), run('Typed', ' Anna')])).toEqual([
      { kind: 'Speech', text: 'Call' },
      { kind: 'Pasted', text: 'SECRET' },
      { kind: 'Speech', text: ' Anna' },
    ]);
  });

  it('joins neighbouring runs of one kind into one segment', () => {
    expect(messageSegments([], [run('Typed', 'Call '), run('Dictated', 'Anna'), run('Foreign', 'A'), run('Foreign', 'B')])).toEqual([
      { kind: 'Speech', text: 'Call Anna' },
      { kind: 'Pasted', text: 'AB' },
    ]);
  });

  it('counts a run with an origin the table does not know as Pasted', () => {
    expect(messageSegments([], [run('Smoothed' as KcBarOrigin, 'x')])).toEqual([{ kind: 'Pasted', text: 'x' }]);
  });

  it('drops blank segments and reports whether anything is left to send', () => {
    expect(messageSegments([{ kind: 'Pasted', text: ' ' }], [run('Typed', '  ')])).toEqual([]);
    expect(hasContent([], ' ')).toBe(false);
    expect(hasContent([{ kind: 'Pasted', text: 'x' }], '')).toBe(true);
    expect(hasContent([], 'x')).toBe(true);
  });

  it('builds only speech and pasted segments for the request and the request type refuses unclassified', () => {
    // @ts-expect-error the request type has no Unclassified kind
    const refused: RequestSegment = { kind: 'Unclassified', text: 'x' };
    expect(refused.text).toBe('x');

    const built: RequestSegment[] = messageSegments(withForeign([], [run('Typed', 'Look: ')], 'B'), [run('Typed', 'Thanks')]);
    expect(built.length).toBe(3);
    expect(built.every((segment) => segment.kind === 'Speech' || segment.kind === 'Pasted')).toBe(true);
  });
});
