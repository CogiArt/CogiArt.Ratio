// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { received } from './received-segments.helper';

const runs = [
  { origin: 'Typed', text: 'one' },
  { origin: 'Dictated', text: ' two' },
  { origin: 'Foreign', text: ' three' },
] as const;
const ONE_BLOCK = [{ kind: 'Pasted', text: 'one two three' }];

const handOver = (provenOnThisPc: unknown) => ({ runs, text: 'one two three', provenOnThisPc: provenOnThisPc as boolean });

describe('received', () => {
  it('adds no block for an empty text', () => {
    for (const keep of [false, true]) {
      expect(received({ runs: [], text: '', provenOnThisPc: true }, keep)).toEqual([]);
    }
  });

  it('keeps nothing of the origins when the policy is strict', () => {
    expect(received(handOver(true), false)).toEqual(ONE_BLOCK);
  });

  it('keeps proven typed and dictated runs as speech and everything else as pasted', () => {
    expect(received(handOver(true), true)).toEqual([
      { kind: 'Speech', text: 'one two' },
      { kind: 'Pasted', text: ' three' },
    ]);
  });

  for (const flag of [false, undefined, 'true', 1]) {
    it(`is one pasted block when provenOnThisPc is ${JSON.stringify(flag)}`, () => {
      expect(received(handOver(flag), true)).toEqual(ONE_BLOCK);
    });
  }

  it('counts a run of an unknown or missing origin as pasted', () => {
    const odd = [{ origin: 'Spoken', text: 'a' }, { text: 'b' }] as unknown as typeof runs;

    expect(received({ runs: odd, text: 'ab', provenOnThisPc: true }, true)).toEqual([{ kind: 'Pasted', text: 'ab' }]);
  });
});
