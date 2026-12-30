// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { CONVERSATION_NOTICE_STORAGE_NAME, CONVERSATION_NOTICE_VERSION } from '../../domain/constants/spoken-conversation.constants';
import { ratioTestProviders } from '../../testing/ratio-test-providers.testing';
import { ConversationNoticeService } from './conversation-notice.service';

const KEY = `ratio.${CONVERSATION_NOTICE_STORAGE_NAME}`;

describe('ConversationNoticeService', () => {
  let service: ConversationNoticeService;

  beforeEach(() => {
    localStorage.removeItem(KEY);
    TestBed.configureTestingModule({ providers: [...ratioTestProviders()] });
    service = TestBed.inject(ConversationNoticeService);
  });

  afterEach(() => localStorage.removeItem(KEY));

  it('keeps only when the notice was read and the version of its text', () => {
    expect(service.read()).toBe(false);

    service.markRead();

    const stored = JSON.parse(localStorage.getItem(KEY) as string) as Record<string, unknown>;
    expect(Object.keys(stored).sort()).toEqual(['readOn', 'version']);
    expect(stored['version']).toBe(CONVERSATION_NOTICE_VERSION);
    expect(service.read()).toBe(true);
  });

  it.each(['not json', 'null', JSON.stringify({ version: CONVERSATION_NOTICE_VERSION - 1, readOn: 'x' })])('asks again for %s', (value) => {
    localStorage.setItem(KEY, value);

    expect(service.read()).toBe(false);
  });
});
