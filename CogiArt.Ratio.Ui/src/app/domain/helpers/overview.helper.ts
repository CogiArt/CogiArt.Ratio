// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The figures of the overview page, all taken from what the API lists: the conversations that wait for the owner's yes, those where an
 * app has to be checked, the newest conversations, the proposals of the memory that wait for a yes and the items that apply. The server
 * keeps conversations in memory only, so there is no history to count per day.
 */
import { CANDIDATE_WAITING, ITEM_ACTIVE } from '../constants/memory.constants';
import { ConversationOverview } from '../models/conversations/conversation-overview.interface';
import { MemoryCandidate } from '../models/memory/memory-candidate.interface';
import { MemoryOverview } from '../models/memory/memory-overview.interface';
import { isWaiting, needsCheck } from './conversation-card.helper';

export const OVERVIEW_ROW_COUNT = 5;

export const waitingConversations = (conversations: readonly ConversationOverview[]): ConversationOverview[] =>
  conversations.filter(isWaiting);

/** A conversation that waits is counted once, as waiting; the bell counts the same way. */
export const conversationsToCheck = (conversations: readonly ConversationOverview[]): ConversationOverview[] =>
  conversations.filter((entry) => needsCheck(entry) && !isWaiting(entry) && !entry.closed);

export function latestConversations(conversations: readonly ConversationOverview[]): ConversationOverview[] {
  return [...conversations].sort((left, right) => Date.parse(right.startedUtc) - Date.parse(left.startedUtc)).slice(0, OVERVIEW_ROW_COUNT);
}

export function waitingSuggestions(memory: MemoryOverview): MemoryCandidate[] {
  return memory.candidates
    .filter((candidate) => candidate.status === CANDIDATE_WAITING)
    .sort((left, right) => Date.parse(right.createdUtc) - Date.parse(left.createdUtc));
}

export const keptItems = (memory: MemoryOverview): number => memory.items.filter((item) => item.status === ITEM_ACTIVE).length;
