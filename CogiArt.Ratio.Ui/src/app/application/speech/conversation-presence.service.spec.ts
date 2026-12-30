// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { CONVERSATION_PRESENCE_INTERVAL_MS } from '../../domain/constants/spoken-conversation.constants';
import { OTHER_RECORDING_TIMEOUT_MS } from '../../domain/constants/voice.constants';
import { conversationChannelProvider, fakeConversationChannel } from '../../testing/conversation-channel.testing';
import { ConversationPresenceService } from './conversation-presence.service';

describe('ConversationPresenceService', () => {
  let channel: ReturnType<typeof fakeConversationChannel>;
  let service: ConversationPresenceService;

  beforeEach(() => {
    vi.useFakeTimers();
    channel = fakeConversationChannel();
    TestBed.configureTestingModule({ providers: [ConversationPresenceService, conversationChannelProvider(channel)] });
    service = TestBed.inject(ConversationPresenceService);
  });

  afterEach(() => vi.useRealTimers());

  it('announces the mode like a recording, renews it in time and ends it', () => {
    service.show(true);
    expect(channel.announceRecordingStarted).toHaveBeenCalledTimes(1);
    const [id] = channel.announceRecordingStarted.mock.calls[0];

    vi.advanceTimersByTime(CONVERSATION_PRESENCE_INTERVAL_MS);
    expect(channel.announceRecordingStarted).toHaveBeenCalledTimes(2);
    expect(channel.announceRecordingStarted).toHaveBeenLastCalledWith(id);
    expect(CONVERSATION_PRESENCE_INTERVAL_MS).toBeLessThan(OTHER_RECORDING_TIMEOUT_MS);

    service.show(false);
    expect(channel.announceRecordingEnded).toHaveBeenCalledWith(id);
    vi.advanceTimersByTime(CONVERSATION_PRESENCE_INTERVAL_MS * 3);
    expect(channel.announceRecordingStarted).toHaveBeenCalledTimes(2);
  });

  it('says nothing while the mode was never on, and ends it when it is destroyed', () => {
    service.show(false);
    expect(channel.announceRecordingEnded).not.toHaveBeenCalled();

    service.show(true);
    TestBed.resetTestingModule();
    expect(channel.announceRecordingEnded).toHaveBeenCalledTimes(1);
  });
});
