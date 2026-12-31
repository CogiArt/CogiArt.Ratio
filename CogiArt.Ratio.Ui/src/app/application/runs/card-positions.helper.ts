// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Notices that a confirmation card may have moved under the owner's pointer. cardsMoved is true when cards were shown before and still
 * are, and an earlier card is gone or has something else above it (connection notices, earlier runs with every line of their memory
 * part (the line that nothing could be checked only where it is shown) and every note about a draft or a read note, earlier cards of its run; lines about calls stand above the cards, draft notes below them), or a
 * run left the conversation or a run lost a note about a draft (a log scrolled to its end then moves its content, also for what
 * stands below a card). cardsAppeared is true when
 * a card is shown that was not shown before.
 * @param before - The runs as the page showed them, oldest first
 * @param after - The runs as the page shows them now
 */
import { STOPPED } from '../../domain/constants/run.constants';
import { RunView } from '../../domain/models/runs/run-view.interface';
import { runsShowingCheckFailed } from './check-failed-line.helper';

const memoryLinesOf = ({ memory }: RunView, checkFailedShown: boolean): readonly unknown[] => [
  checkFailedShown,
  memory.state,
  memory.incomplete,
  memory.capReached,
  memory.commandDiscarded,
  memory.selectionCapped,
  memory.pastedKeywordsSkipped,
  memory.searchSentenceUsed,
  memory.offered.length,
  memory.stored.length,
  memory.stored.filter((item) => memory.mayContradict.some((entry) => entry.storedItemId === item.id)).length,
  memory.activeItems.length > 0,
  memory.dose,
  memory.doseCount,
  !!memory.correction,
];

const callsOf = (run: RunView): number => run.calls?.length ?? 0;

const draftsOf = (run: RunView): number => (run.drafts?.length ?? 0) + (run.readNotes?.length ?? 0);

const heightOf = (run: RunView, checkFailedShown: boolean): string =>
  [run.id, run.messages.length, callsOf(run), run.callNotices.length, draftsOf(run), run.status === STOPPED, ...memoryLinesOf(run, checkFailedShown)].join();

function cardPositions(runs: readonly RunView[]): ReadonlyMap<string, string> {
  const positions = new Map<string, string>();
  let above = (runs.at(-1)?.notices.length ?? 0) + ';';
  const checkFailedShown = runsShowingCheckFailed(runs);
  for (const run of runs) {
    let before = above + run.id + ':' + run.messages.length + ':' + callsOf(run);
    for (const pending of run.pending) {
      positions.set(pending.id, before);
      before += '|' + pending.id;
    }
    above += heightOf(run, checkFailedShown.has(run.id)) + ',' + run.pending.map((pending) => pending.id).join() + ';';
  }
  return positions;
}

export function cardsMoved(before: readonly RunView[], after: readonly RunView[]): boolean {
  const earlier = cardPositions(before);
  const now = cardPositions(after);
  if (earlier.size === 0 || now.size === 0) {
    return false;
  }

  const runGone = before.some((run) => !after.some((existing) => existing.id === run.id));
  const noteGone = before.some((run) => after.some((existing) => existing.id === run.id && draftsOf(existing) < draftsOf(run)));
  return runGone || noteGone || [...earlier].some(([id, above]) => now.get(id) !== above);
}

export function cardsAppeared(before: readonly RunView[], after: readonly RunView[]): boolean {
  const earlier = cardPositions(before);
  return [...cardPositions(after).keys()].some((id) => !earlier.has(id));
}
