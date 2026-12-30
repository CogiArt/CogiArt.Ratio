// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Values of the promises for specs, shaped like the API's JSON: the state with the switch off and an open line.
 * @param changes - Fields that differ from the default
 */
import { PromiseLine } from '../domain/models/promises/promise-line.interface';
import { PromiseState } from '../domain/models/promises/promise-state.interface';

export const PROMISES_URL = '/api/promises';

export function promiseState(changes: Partial<PromiseState> = {}): PromiseState {
  return {
    enabled: false,
    sinceUtc: null,
    receiver: { provider: 'Example', model: 'example-model' },
    measuredModel: 'measured-model',
    timeZone: 'Europe/Zurich',
    lastRoundUtc: null,
    notKept: 0,
    unanswered: 0,
    leftForNextDay: 0,
    hint: null,
    halted: false,
    lines: [],
    offersEnabled: false,
    offerHint: null,
    offersHalted: false,
    ...changes,
  };
}

export function promiseLine(changes: Partial<PromiseLine> = {}): PromiseLine {
  return {
    id: 'promise',
    matter: 'Send the file',
    dueOn: null,
    saidUtc: '2026-12-29T09:00:00Z',
    quote: 'I will send the file',
    runId: '77777777-7777-7777-7777-777777777777',
    conversationId: '66666666-6666-6666-6666-666666666666',
    kept: false,
    end: null,
    ...changes,
  };
}
