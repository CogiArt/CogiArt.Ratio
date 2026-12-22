// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { ConversationBroadcastChannel } from './conversation-broadcast.channel';

class FakeBroadcastChannel {
  static last: FakeBroadcastChannel;
  onmessage: ((event: { data: unknown }) => void) | null = null;
  readonly postMessage = vi.fn();
  readonly close = vi.fn();
  constructor(readonly name: string) {
    FakeBroadcastChannel.last = this;
  }
}

describe('ConversationBroadcastChannel', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('posts, reports what arrives and closes with the app', () => {
    vi.stubGlobal('BroadcastChannel', FakeBroadcastChannel);
    const channel = TestBed.inject(ConversationBroadcastChannel);
    const heard: unknown[] = [];
    channel.messages.subscribe((message) => heard.push(message));

    channel.post({ type: 'x' });
    FakeBroadcastChannel.last.onmessage!({ data: 'y' });

    expect(FakeBroadcastChannel.last.name).toBe('ratio-conversation');
    expect(FakeBroadcastChannel.last.postMessage).toHaveBeenCalledWith({ type: 'x' });
    expect(heard).toEqual(['y']);
    TestBed.resetTestingModule();
    expect(FakeBroadcastChannel.last.close).toHaveBeenCalled();
  });

  it('does nothing where the browser has no BroadcastChannel', () => {
    vi.stubGlobal('BroadcastChannel', undefined);

    expect(() => TestBed.inject(ConversationBroadcastChannel).post({ type: 'x' })).not.toThrow();
  });
});
