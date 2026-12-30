// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Under which runs the line stands that the memory pass could not check: only under the last run of a series of failed passes of a
 * conversation, so an outage does not repeat it under every answer. A series ends with a run whose pass worked (also one that only
 * discarded a command). Runs without a pass result (stopped, waiting for their pass, late, unreadable without a failure) stand for
 * nothing, so the earlier line stays while the newest pass still runs.
 * @param runs - The runs in their own order, oldest first
 * @returns The ids of the runs that show the line
 */
import { MEMORY_DONE, MEMORY_NOT_NOTED } from '../../domain/constants/memory.constants';
import { ANSWERED } from '../../domain/constants/run.constants';
import { RunView } from '../../domain/models/runs/run-view.interface';

const hasPassResult = ({ status, memory }: RunView): boolean =>
  status === ANSWERED && (memory.checkFailed || memory.commandDiscarded || memory.state === MEMORY_DONE || memory.state === MEMORY_NOT_NOTED);

export function runsShowingCheckFailed(runs: readonly RunView[]): ReadonlySet<string> {
  const shown = new Set<string>();
  const nextFailed = new Map<string | undefined, boolean>();
  for (const run of [...runs].reverse()) {
    if (run.memory.checkFailed && !nextFailed.get(run.conversationId)) {
      shown.add(run.id);
    }
    if (hasPassResult(run)) {
      nextFailed.set(run.conversationId, run.memory.checkFailed);
    }
  }
  return shown;
}
