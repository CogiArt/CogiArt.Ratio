// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { FILTER_ALL, LIST_REFRESH_AFTER_EXPIRY_MS, LIST_REFRESH_WORKING_MS } from '../../domain/constants/conversation.constants';
import { ConversationOverview } from '../../domain/models/conversations/conversation-overview.interface';
import { conversation } from '../../testing/conversation-fixtures.testing';
import { ConversationsStore } from './conversations.store';

const PATH = '/api/conversations';

describe('ConversationsStore', () => {
  let store: ConversationsStore;
  let http: HttpTestingController;

  const answer = (conversations: ConversationOverview[]): void => http.expectOne(PATH).flush({ conversations, keptMinutes: 30 });

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    store = TestBed.inject(ConversationsStore);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => vi.useRealTimers());

  it('empties everything on reset and drops an answer that is still on its way', () => {
    store.load();
    answer([conversation()]);
    store.query.set('spitex');
    store.filter.set('done');
    store.load();
    const late = http.expectOne(PATH);

    store.reset();
    late.flush({ conversations: [conversation()], keptMinutes: 30 });

    expect(store.conversations()).toEqual([]);
    expect(store.loaded()).toBe(false);
    expect(store.query()).toBe('');
    expect(store.filter()).toBe(FILTER_ALL);
  });

  it('reads again only while a conversation works, and not after a reset', () => {
    store.load();
    answer([conversation()]);
    vi.advanceTimersByTime(LIST_REFRESH_WORKING_MS * 5);
    http.expectNone(PATH);

    store.load();
    answer([conversation({ status: 'Working' })]);
    vi.advanceTimersByTime(LIST_REFRESH_WORKING_MS);
    answer([conversation({ status: 'Working' })]);
    store.reset();
    vi.advanceTimersByTime(LIST_REFRESH_WORKING_MS * 5);
    http.expectNone(PATH);
  });

  it('reads again once a waiting card has run out', () => {
    const inOneMinute = new Date(Date.now() + 60_000).toISOString();
    store.load();
    answer([conversation({ status: 'AwaitingConfirmation', decideByUtc: inOneMinute })]);

    vi.advanceTimersByTime(60_000);
    http.expectNone(PATH);
    vi.advanceTimersByTime(LIST_REFRESH_AFTER_EXPIRY_MS);
    answer([conversation({ status: 'Stopped' })]);
  });
});
