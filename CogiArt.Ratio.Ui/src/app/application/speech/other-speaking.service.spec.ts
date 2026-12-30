// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { OTHER_SPEAKING_TIMEOUT_MS } from '../../domain/constants/spoken-conversation.constants';
import { conversationChannelProvider, fakeConversationChannel } from '../../testing/conversation-channel.testing';
import { OtherSpeakingService } from './other-speaking.service';

describe('OtherSpeakingService', () => {
  let channel: ReturnType<typeof fakeConversationChannel>;
  let service: OtherSpeakingService;

  beforeEach(() => {
    vi.useFakeTimers();
    channel = fakeConversationChannel();
    TestBed.configureTestingModule({ providers: [conversationChannelProvider(channel)] });
    service = TestBed.inject(OtherSpeakingService);
  });

  afterEach(() => vi.useRealTimers());

  it('is active from the announced start to the announced end', () => {
    expect(service.active()).toBe(false);
    channel.speaking.next();
    expect(service.active()).toBe(true);
    channel.speakingEnded.next();
    expect(service.active()).toBe(false);
  });

  it('forgets a window that never says it ended', () => {
    channel.speaking.next();

    vi.advanceTimersByTime(OTHER_SPEAKING_TIMEOUT_MS - 1);
    expect(service.active()).toBe(true);
    vi.advanceTimersByTime(1);
    expect(service.active()).toBe(false);
  });
});
