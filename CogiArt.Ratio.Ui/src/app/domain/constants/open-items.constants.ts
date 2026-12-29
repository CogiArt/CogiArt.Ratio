// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const OPEN_ITEMS_PATH = '/api/open-items';
export const OPEN_ITEMS_DECISION_SEGMENT = 'decision';
export const OPEN_ITEMS_FIRST_ROWS = 5;

export type OpenItemSource = 'Dictor' | 'Auditus';
export type OpenItemKind = 'DraftWaiting' | 'QuestionWaiting' | 'Message';
export type OpenItemReadState = 'NotConnected' | 'NotAllowed' | 'NotReached' | 'Read';
export type OpenItemEnd = 'ReadDone' | 'DoneByOwner' | 'NotNeeded' | 'Expired';
export type OpenItemDecision = 'Done' | 'NotNeeded' | 'Undo';

export const OPEN_ITEM_READ: OpenItemReadState = 'Read';
export const OPEN_ITEM_NOT_REACHED: OpenItemReadState = 'NotReached';
export const OPEN_ITEM_READ_DONE: OpenItemEnd = 'ReadDone';
export const OPEN_ITEMS_FAILED_KEY = 'ratio.open-items.failed';

export const OPEN_ITEM_KIND_KEYS: Readonly<Record<OpenItemKind, string>> = {
  DraftWaiting: 'ratio.open-items.kind.draft',
  QuestionWaiting: 'ratio.open-items.kind.question',
  Message: 'ratio.open-items.kind.message',
};

export const OPEN_ITEM_UNTITLED_KEYS: Readonly<Record<OpenItemSource, string>> = {
  Dictor: 'ratio.open-items.untitled.dictor',
  Auditus: 'ratio.open-items.untitled.auditus',
};

export const OPEN_ITEM_END_KEYS: Readonly<Record<OpenItemEnd, string>> = {
  ReadDone: 'ratio.open-items.end.read-done',
  DoneByOwner: 'ratio.open-items.end.done',
  NotNeeded: 'ratio.open-items.end.not-needed',
  Expired: 'ratio.open-items.end.expired',
};

export const OPEN_ITEM_STATE_KEYS: Readonly<Record<OpenItemReadState, string>> = {
  NotConnected: 'ratio.open-items.source.not-connected',
  NotAllowed: 'ratio.open-items.source.not-allowed',
  NotReached: 'ratio.open-items.source.not-reached',
  Read: 'ratio.open-items.source.read',
};

export const OPEN_ITEM_NOT_REACHED_SINCE_KEY = 'ratio.open-items.source.not-reached-since';
