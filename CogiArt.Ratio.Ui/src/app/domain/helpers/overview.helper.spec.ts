// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { conversation } from '../../testing/conversation-fixtures.testing';
import { memoryCandidate, memoryItem, memoryOverview } from '../../testing/memory-fixtures.testing';
import { conversationsToCheck, keptItems, latestConversations, waitingConversations, waitingSuggestions } from './overview.helper';

const waiting = conversation({ id: 'w', status: 'AwaitingConfirmation', checkApps: ['Dictor'], startedUtc: '2026-12-20T08:00:00Z' });
const unsure = conversation({ id: 'u', checkApps: ['Dictor'], startedUtc: '2026-12-21T08:00:00Z' });
const done = conversation({ id: 'd', startedUtc: '2026-12-22T08:00:00Z' });

describe('overview figures', () => {
  it('counts the conversations that wait for a yes, and apart from them those to check', () => {
    expect(waitingConversations([waiting, unsure, done]).map((entry) => entry.id)).toEqual(['w']);
    expect(conversationsToCheck([waiting, unsure, done]).map((entry) => entry.id)).toEqual(['u']);
  });

  it('no longer counts a closed conversation as to check', () => {
    expect(conversationsToCheck([conversation({ checkApps: ['Dictor'], current: false, closed: true })])).toEqual([]);
  });

  it('lists the newest conversations first, at most five', () => {
    const many = Array.from({ length: 7 }, (_, day) => conversation({ id: `${day}`, startedUtc: `2026-12-1${day}T08:00:00Z` }));

    expect(latestConversations(many).map((entry) => entry.id)).toEqual(['6', '5', '4', '3', '2']);
  });

  it('takes only the waiting proposals, the newest first', () => {
    const overview = memoryOverview(
      [],
      [
        memoryCandidate({ id: 'old', createdUtc: '2026-12-01T08:00:00Z' }),
        memoryCandidate({ id: 'no', status: 'Rejected' }),
        memoryCandidate({ id: 'new', createdUtc: '2026-12-09T08:00:00Z' }),
      ],
    );

    expect(waitingSuggestions(overview).map((entry) => entry.id)).toEqual(['new', 'old']);
  });

  it('counts only the items that apply', () => {
    const overview = memoryOverview([memoryItem({ id: 'a' }), memoryItem({ id: 'w', status: 'Withdrawn' })]);

    expect(keptItems(overview)).toBe(1);
  });
});
