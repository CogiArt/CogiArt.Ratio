// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OpenItem } from '../domain/models/open-items/open-item.interface';
import { OpenItems } from '../domain/models/open-items/open-items.interface';

export function openItem(change: Partial<OpenItem> = {}): OpenItem {
  return {
    id: 'one',
    source: 'Dictor',
    kind: 'DraftWaiting',
    title: 'Offer',
    detail: null,
    createdUtc: '2026-12-20T08:00:00Z',
    dueOn: null,
    link: null,
    end: null,
    endedUtc: null,
    ...change,
  };
}

export function openItems(change: Partial<OpenItems> = {}): OpenItems {
  return {
    open: [],
    ended: [],
    sources: [
      { source: 'Dictor', state: 'Read', readUtc: '2026-12-29T08:00:00Z', hasMore: false },
      { source: 'Auditus', state: 'Read', readUtc: '2026-12-29T08:00:00Z', hasMore: false },
    ],
    names: null,
    finishedCount: 0,
    finishedByOwnerCount: 0,
    shownDays: 30,
    ...change,
  };
}
