// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Conversations of the list route as specs need them: an answered one by default.
 */
import { ConversationOverview } from '../domain/models/conversations/conversation-overview.interface';

export function conversation(changes: Partial<ConversationOverview> = {}): ConversationOverview {
  return {
    id: '11111111-1111-1111-1111-111111111111',
    runIds: ['11111111-1111-1111-1111-111111111111'],
    startedUtc: '2026-12-23T08:00:00Z',
    current: true,
    status: 'Answered',
    stopReason: 'None',
    asksToWrite: false,
    waitingApp: null,
    decideByUtc: null,
    checkApps: [],
    somethingNotDone: false,
    title: 'What came in today?',
    answer: 'Two messages came in.',
    searchText: 'What came in today? Two messages came in.',
    closed: false,
    ...changes,
  };
}
