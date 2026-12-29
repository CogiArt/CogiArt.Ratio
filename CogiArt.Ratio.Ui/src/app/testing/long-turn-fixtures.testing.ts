// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Values of the weekly reading for specs, shaped like the API's JSON: the state with the switch off, a finished reading and a guess.
 * @param changes - Fields that differ from the default
 */
import { LongTurnReading } from '../domain/models/memory/long-turn-reading.interface';
import { LongTurnState } from '../domain/models/memory/long-turn-state.interface';
import { MemoryGuess } from '../domain/models/memory/memory-guess.interface';

export const GUESS_ID = '55555555-5555-5555-5555-555555555555';
export const LONG_TURNS_URL = '/api/memory/long-turns';
export const GUESSES_URL = `${LONG_TURNS_URL}/guesses`;

export function longTurnState(changes: Partial<LongTurnState> = {}): LongTurnState {
  return {
    enabled: false,
    sinceUtc: null,
    lastReading: null,
    receiver: { provider: 'Example', model: 'example-model' },
    counts: { shown: 0, waiting: 0, declined: 0 },
    timeZone: 'Europe/Zurich',
    ...changes,
  };
}

export function longTurnReading(changes: Partial<LongTurnReading> = {}): LongTurnReading {
  return { startedUtc: '2026-12-28T00:10:00Z', outcome: 'Completed', messages: 12, leftOutByLimit: 0, named: 1, stored: 1, ...changes };
}

export function memoryGuess(changes: Partial<MemoryGuess> = {}): MemoryGuess {
  return {
    id: GUESS_ID,
    matter: 'Steuererklärung',
    turn: 'Year',
    foundUtc: '2026-12-28T00:10:00Z',
    shownUtc: '2026-12-28T00:11:00Z',
    message: 'Ich muss noch die Steuererklärung machen.',
    messageUtc: '2026-12-20T09:00:00Z',
    conversationId: '66666666-6666-6666-6666-666666666666',
    runId: '77777777-7777-7777-7777-777777777777',
    ...changes,
  };
}
