// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarOrigin } from '@cogiart/common/bar';
import { SEGMENT_KIND_OF_ORIGIN, segmentKindOfOrigin } from './segment-kind-of-origin.helper';

describe('segmentKindOfOrigin', () => {
  it.each([
    [KcBarOrigin.TYPED, 'Speech'],
    [KcBarOrigin.DICTATED, 'Speech'],
    [KcBarOrigin.FOREIGN, 'Pasted'],
    [KcBarOrigin.HEARD, 'Heard'],
  ])('maps the origin %s to %s', (origin, kind) => {
    expect(segmentKindOfOrigin(origin)).toBe(kind);
  });

  it.each(['Smoothed', 'typed', '', 'toString', '__proto__', 'constructor'])('maps the unknown origin "%s" to Pasted', (origin) => {
    expect(segmentKindOfOrigin(origin)).toBe('Pasted');
  });

  it('maps a missing origin to Pasted', () => {
    expect(segmentKindOfOrigin(undefined as unknown as string)).toBe('Pasted');
    expect(segmentKindOfOrigin(null as unknown as string)).toBe('Pasted');
  });

  it('is total: it has exactly the origins of the library, so a new origin fails here until Ratio decides', () => {
    expect(Object.keys(SEGMENT_KIND_OF_ORIGIN).sort()).toEqual(Object.values(KcBarOrigin).sort());
  });

  it('lets only Typed and Dictated become Speech', () => {
    const speech = Object.entries(SEGMENT_KIND_OF_ORIGIN)
      .filter(([, kind]) => kind === 'Speech')
      .map(([origin]) => origin)
      .sort();
    expect(speech).toEqual([KcBarOrigin.DICTATED, KcBarOrigin.TYPED]);
  });
});
