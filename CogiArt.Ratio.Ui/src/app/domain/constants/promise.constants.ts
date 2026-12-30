// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The values of the promises as the UI uses them: the route below the API, the segments, the owner's decisions on a line, the words
 * of an ended line, the one answer the offer of help takes and the texts of the help with a line.
 */
export type PromiseEnd = 'Done' | 'NotNeeded' | 'NoPromise';
export type PromiseDecision = 'Done' | 'NotNeeded' | 'NoPromise' | 'Keep' | 'Undo';

export const PROMISES_PATH = '/api/promises';
export const PROMISES_ON_SEGMENT = 'on';
export const PROMISES_OFF_SEGMENT = 'off';
export const PROMISES_DECISION_SEGMENT = 'decision';
export const PROMISES_OFFERS_SEGMENT = 'offers';
export const PROMISES_OFFER_SEGMENT = 'offer';

export const OFFER_NO = 'No';

export const HELP_PREPARED_KEY = 'ratio.help.prepared';
export const HELP_PREPARED_QUOTE_KEY = 'ratio.help.prepared-quote';
export const HELP_QUESTION_WEEKDAY_KEY = 'ratio.help.question-weekday';
export const HELP_QUESTION_DATE_KEY = 'ratio.help.question-date';
export const HELP_WEEKDAY_DAYS = 6;

export const PROMISE_END_KEYS: Readonly<Record<PromiseEnd, string>> = {
  Done: 'ratio.open-items.done',
  NotNeeded: 'ratio.open-items.not-needed',
  NoPromise: 'ratio.promises.no-promise',
};
