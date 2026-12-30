// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { runsShowingCheckFailed } from './check-failed-line.helper';
import { EMPTY_RUN_MEMORY, MEMORY_NOT_NOTED, MEMORY_UNAVAILABLE } from '../../domain/constants/memory.constants';
import { ANSWERED, STOPPED } from '../../domain/constants/run.constants';
import { RunMemory } from '../../domain/models/memory/run-memory.interface';
import { RunView } from '../../domain/models/runs/run-view.interface';

describe('runsShowingCheckFailed', () => {
  const run = (id: string, memory: Partial<RunMemory>, changes: Partial<RunView> = {}): RunView => ({
    id,
    conversationId: 'one',
    status: ANSWERED,
    stopReason: 'None',
    messages: [],
    messageCount: 0,
    pending: [],
    notices: [],
    callNotices: [],
    memory: { ...EMPTY_RUN_MEMORY, ...memory },
    ...changes,
  });
  const failed: Partial<RunMemory> = { state: MEMORY_NOT_NOTED, checkFailed: true };
  const shown = (...runs: RunView[]) => [...runsShowingCheckFailed(runs)].sort();

  it('names the last run of a series of failed passes', () => {
    expect(shown(run('a', failed), run('b', failed), run('c', failed))).toEqual(['c']);
  });

  it('skips a stopped run, whose memory says NotNoted without a pass', () => {
    expect(shown(run('a', failed), run('b', { state: MEMORY_NOT_NOTED }, { status: STOPPED }), run('c', failed))).toEqual(['c']);
    expect(shown(run('a', failed), run('b', { state: MEMORY_NOT_NOTED }, { status: STOPPED }))).toEqual(['a']);
  });

  it('keeps a failure whose memory can no longer be read, and lets an unreadable run without one stand for nothing', () => {
    const unreadable = { state: MEMORY_UNAVAILABLE };

    expect(shown(run('a', failed), run('b', { ...failed, ...unreadable }))).toEqual(['b']);
    expect(shown(run('a', failed), run('b', unreadable), run('c', failed))).toEqual(['c']);
  });

  it('counts each conversation by itself', () => {
    expect(shown(run('a', failed), run('b', failed, { conversationId: 'two' }))).toEqual(['a', 'b']);
  });
});
