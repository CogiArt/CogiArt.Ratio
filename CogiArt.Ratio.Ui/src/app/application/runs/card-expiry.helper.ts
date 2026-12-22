// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The next time a shown waiting run is worth reading again because its last card ran out (the server then answers it as stopped), or
 * null when no card still runs out. A time that already passed is not named again, so a run is read once per expiry.
 * @param runs - The runs as the page shows them
 * @param now - The current time in milliseconds
 */
import { AWAITING_CONFIRMATION, CARD_EXPIRY_REREAD_DELAY_MS } from '../../domain/constants/run.constants';
import { RunView } from '../../domain/models/runs/run-view.interface';

export function nextCardExpiry(runs: readonly RunView[], now: number): { runId: string; at: number } | null {
  const due = runs
    .filter((run) => run.status === AWAITING_CONFIRMATION && run.pending.length > 0)
    .map((run) => ({
      runId: run.id,
      at: Math.max(...run.pending.map((pending) => Date.parse(pending.expiresUtc))) + CARD_EXPIRY_REREAD_DELAY_MS,
    }))
    .filter((expiry) => expiry.at > now)
    .sort((left, right) => left.at - right.at);
  return due[0] ?? null;
}
