// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Runs as the API answers them, for the specs of the conversation across reload, close and the channel between the windows.
 */
import { EMPTY_RUN_MEMORY } from '../domain/constants/memory.constants';
import { RunView } from '../domain/models/runs/run-view.interface';

export const RUN_A = '11111111-1111-1111-1111-111111111111';
export const RUN_B = '22222222-2222-2222-2222-222222222222';
export const RUN_C = '33333333-3333-3333-3333-333333333333';
export const CARD_A = '44444444-4444-4444-4444-444444444444';
export const CARD_B = '55555555-5555-5555-5555-555555555555';
export const CURRENT_URL = '/api/runs/current';
export const CLOSE_URL = '/api/runs/current/close';

export const answeredRun = (id: string, sequence: number, text = 'answer ' + sequence): RunView => ({
  id,
  status: 'Answered',
  stopReason: 'None',
  messages: [{ role: 'Assistant', text, segments: [] }],
  messageCount: 1,
  pending: [],
  notices: [],
  callNotices: [],
  memory: EMPTY_RUN_MEMORY,
  sequence,
  foreignContent: false,
});

export const waitingRun = (id: string, sequence: number, card = CARD_A): RunView => ({
  ...answeredRun(id, sequence),
  status: 'AwaitingConfirmation',
  pending: [{ id: card, connectionName: 'Dictor', toolName: 'create_draft', title: null, arguments: '{}', expiresUtc: '2026-12-22T12:00:00Z', earlierCallMayHaveRun: false }],
});

export const workingRun = (id: string, sequence: number): RunView => ({ ...answeredRun(id, sequence), status: 'Working' });
