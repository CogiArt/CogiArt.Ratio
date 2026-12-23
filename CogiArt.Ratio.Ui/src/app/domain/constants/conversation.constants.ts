// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The values of the start page "Conversations": the list route, the filter choices (each a real state of a conversation), the label
 * of each chip, the texts of a card, the query parameter that opens a conversation and its value for the current one, how often the
 * list is read again while a conversation works and how long after a waiting card ran out, and the format of a card's time.
 */
export const CONVERSATIONS_PATH = '/api/conversations';
export const CONVERSATION_PARAMETER = 'conversation';
export const CURRENT_CONVERSATION = 'current';

export type ConversationView = 'list' | 'current' | 'past';
export type ConversationFilter = 'all' | 'waiting' | 'orders' | 'done';

export const FILTER_ALL: ConversationFilter = 'all';
export const FILTER_WAITING: ConversationFilter = 'waiting';
export const FILTER_ORDERS: ConversationFilter = 'orders';
export const FILTER_DONE: ConversationFilter = 'done';

export const FILTER_KEYS: Readonly<Record<ConversationFilter, string>> = {
  all: 'ratio.conversations.filter.all',
  waiting: 'ratio.conversations.chip.waiting',
  orders: 'ratio.conversations.filter.orders',
  done: 'ratio.conversations.chip.done',
};

export const CHIP_WAITING_KEY = 'ratio.conversations.chip.waiting';
export const CHIP_WORKING_KEY = 'ratio.conversations.chip.working';
export const CHIP_ORDER_KEY = 'ratio.conversations.chip.order';
export const CHIP_CHECK_KEY = 'ratio.conversations.chip.check';
export const CHIP_NOT_DONE_KEY = 'ratio.conversations.chip.not-done';
export const CHIP_DONE_KEY = 'ratio.conversations.chip.done';
export const CHIP_CANCELLED_KEY = 'ratio.conversations.chip.cancelled';

export const SENTENCE_WORKING_KEY = 'ratio.conversations.sentence.working';
export const SENTENCE_WAITING_KEY = 'ratio.conversations.sentence.waiting';
export const SENTENCE_NO_ANSWER_KEY = 'ratio.conversations.sentence.no-answer';
export const TODO_DECIDE_KEY = 'ratio.conversations.todo.decide';
export const TODO_CHECK_KEY = 'ratio.conversations.todo.check';
export const TODO_ASK_AGAIN_KEY = 'ratio.conversations.todo.ask-again';
export const SEARCH_PLACEHOLDER_KEY = 'ratio.conversations.search';

export const CANCELLED_REASON = 'Cancelled';
export const LIST_REFRESH_WORKING_MS = 2000;
export const LIST_REFRESH_AFTER_EXPIRY_MS = 1000;
export const CARD_TIME_FORMAT = 'yyyy-MM-dd HH:mm';
