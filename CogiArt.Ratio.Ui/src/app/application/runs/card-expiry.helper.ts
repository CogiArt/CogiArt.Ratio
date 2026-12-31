// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The next time a shown waiting run is worth reading again because its last card ran out (the server then answers it as stopped), or
 * null when no card runs out. A run whose time has passed by the clock here and that still waits is read again after
 * CARD_EXPIRY_RECHECK_MS, because the server decides by its own clock; CARD_EXPIRY_RECHECK_WINDOW_MS after that time it is left.
 * @param runs - The runs as the page shows them
 * @param now - The current time in milliseconds
 */
import { AWAITING_CONFIRMATION, CARD_EXPIRY_RECHECK_MS, CARD_EXPIRY_RECHECK_WINDOW_MS, CARD_EXPIRY_REREAD_DELAY_MS } from '../../domain/constants/run.constants';
import { RunView } from '../../domain/models/runs/run-view.interface';

export function nextCardExpiry(runs: readonly RunView[], now: number): { runId: string; at: number } | null {
  const due = runs
    .filter((run) => run.status === AWAITING_CONFIRMATION && run.pending.length > 0)
    .map((run) => {
      const at = Math.max(...run.pending.map((pending) => Date.parse(pending.expiresUtc))) + CARD_EXPIRY_REREAD_DELAY_MS;
      const recheck = now - at < CARD_EXPIRY_RECHECK_WINDOW_MS ? now + CARD_EXPIRY_RECHECK_MS : at;
      return { runId: run.id, at: at > now ? at : recheck };
    })
    .filter((expiry) => expiry.at > now)
    .sort((left, right) => left.at - right.at);
  return due[0] ?? null;
}
