// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The values of the promises as the UI uses them: the route below the API, the segments, the owner's decisions on a line and the words
 * of an ended line.
 */
export type PromiseEnd = 'Done' | 'NotNeeded' | 'NoPromise';
export type PromiseDecision = 'Done' | 'NotNeeded' | 'NoPromise' | 'Keep' | 'Undo';

export const PROMISES_PATH = '/api/promises';
export const PROMISES_ON_SEGMENT = 'on';
export const PROMISES_OFF_SEGMENT = 'off';
export const PROMISES_DECISION_SEGMENT = 'decision';

export const PROMISE_END_KEYS: Readonly<Record<PromiseEnd, string>> = {
  Done: 'ratio.open-items.done',
  NotNeeded: 'ratio.open-items.not-needed',
  NoPromise: 'ratio.promises.no-promise',
};
