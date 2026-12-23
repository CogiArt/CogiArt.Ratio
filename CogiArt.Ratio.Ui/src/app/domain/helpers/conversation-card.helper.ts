// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a conversation card says, derived from the real state the server reports: its chips, its one sentence, what the owner has to
 * do, and whether search and filter keep it. A conversation that works or waits is never filtered or searched away.
 */
import {
  CANCELLED_REASON,
  CHIP_CANCELLED_KEY,
  CHIP_CHECK_KEY,
  CHIP_DONE_KEY,
  CHIP_NOT_DONE_KEY,
  CHIP_ORDER_KEY,
  CHIP_WAITING_KEY,
  CHIP_WORKING_KEY,
  ConversationFilter,
  FILTER_DONE,
  FILTER_ORDERS,
  FILTER_WAITING,
  SENTENCE_NO_ANSWER_KEY,
  SENTENCE_WAITING_KEY,
  SENTENCE_WORKING_KEY,
  TODO_ASK_AGAIN_KEY,
  TODO_CHECK_KEY,
  TODO_DECIDE_KEY,
} from '../constants/conversation.constants';
import { AWAITING_CONFIRMATION, STOP_REASON_KEYS, STOPPED, WORKING } from '../constants/run.constants';
import { ConversationChip } from '../models/conversations/conversation-chip.interface';
import { ConversationOverview } from '../models/conversations/conversation-overview.interface';
import { ConversationText } from '../models/conversations/conversation-text.interface';

const APP_SEPARATOR = ', ';

export const isUnfinished = (conversation: ConversationOverview): boolean =>
  conversation.status === WORKING || conversation.status === AWAITING_CONFIRMATION;

export const isWaiting = (conversation: ConversationOverview): boolean => conversation.status === AWAITING_CONFIRMATION;

export const needsCheck = (conversation: ConversationOverview): boolean => conversation.checkApps.length > 0;

const isDone = (conversation: ConversationOverview): boolean =>
  conversation.status === 'Answered' && !needsCheck(conversation) && !conversation.somethingNotDone;

export function chipsOf(conversation: ConversationOverview): ConversationChip[] {
  const chips: ConversationChip[] = [];
  if (isWaiting(conversation)) chips.push({ key: CHIP_WAITING_KEY, tone: 'waiting' });
  if (conversation.status === WORKING) chips.push({ key: CHIP_WORKING_KEY, tone: 'neutral' });
  if (conversation.asksToWrite) chips.push({ key: CHIP_ORDER_KEY, tone: 'neutral' });
  if (needsCheck(conversation)) chips.push({ key: CHIP_CHECK_KEY, tone: 'check' });
  if (conversation.status === STOPPED && conversation.stopReason === CANCELLED_REASON) chips.push({ key: CHIP_CANCELLED_KEY, tone: 'neutral' });
  if (!needsCheck(conversation) && conversation.somethingNotDone) chips.push({ key: CHIP_NOT_DONE_KEY, tone: 'check' });
  if (isDone(conversation)) chips.push({ key: CHIP_DONE_KEY, tone: 'done' });
  return chips;
}

export function sentenceOf(conversation: ConversationOverview): ConversationText | string {
  if (conversation.status === WORKING) return { key: SENTENCE_WORKING_KEY, app: '' };
  if (isWaiting(conversation)) return { key: SENTENCE_WAITING_KEY, app: conversation.waitingApp ?? '' };
  if (conversation.status === STOPPED) return { key: STOP_REASON_KEYS[conversation.stopReason] ?? SENTENCE_NO_ANSWER_KEY, app: '' };
  return conversation.answer || { key: SENTENCE_NO_ANSWER_KEY, app: '' };
}

export function todoOf(conversation: ConversationOverview): ConversationText | null {
  if (isWaiting(conversation)) return { key: TODO_DECIDE_KEY, app: conversation.waitingApp ?? '' };
  if (needsCheck(conversation)) return { key: TODO_CHECK_KEY, app: conversation.checkApps.join(APP_SEPARATOR) };
  if (conversation.status === STOPPED && conversation.stopReason !== CANCELLED_REASON) return { key: TODO_ASK_AGAIN_KEY, app: '' };
  return null;
}

function passesFilter(conversation: ConversationOverview, filter: ConversationFilter): boolean {
  if (filter === FILTER_WAITING) return isWaiting(conversation);
  if (filter === FILTER_ORDERS) return conversation.asksToWrite;
  if (filter === FILTER_DONE) return isDone(conversation);
  return true;
}

export function visibleConversations(
  conversations: readonly ConversationOverview[],
  query: string,
  filter: ConversationFilter,
): ConversationOverview[] {
  const needle = query.trim().toLocaleLowerCase();
  return conversations.filter(
    (conversation) =>
      isUnfinished(conversation) ||
      (passesFilter(conversation, filter) && (needle === '' || conversation.searchText.toLocaleLowerCase().includes(needle))),
  );
}
