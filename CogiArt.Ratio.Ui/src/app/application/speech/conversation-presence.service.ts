// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells the other windows that a spoken conversation runs here, the same way a recording is told (so none of them reads aloud into
 * its microphone), and repeats it before their timeout runs out. Provided by the composer that holds the mode; it ends with it.
 * @param active - Whether the mode runs
 */
import { DestroyRef, inject, Injectable } from '@angular/core';
import { CONVERSATION_PRESENCE_INTERVAL_MS } from '../../domain/constants/spoken-conversation.constants';
import { ConversationChannelService } from '../panel/conversation-channel.service';

@Injectable()
export class ConversationPresenceService {
  private readonly channel = inject(ConversationChannelService);
  private readonly recorderId = crypto.randomUUID();
  private timer: ReturnType<typeof setInterval> | null = null;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.show(false));
  }

  show(active: boolean): void {
    if (active === (this.timer !== null)) return;
    if (this.timer === null) {
      this.channel.announceRecordingStarted(this.recorderId);
      this.timer = setInterval(() => this.channel.announceRecordingStarted(this.recorderId), CONVERSATION_PRESENCE_INTERVAL_MS);
      return;
    }

    clearInterval(this.timer);
    this.timer = null;
    this.channel.announceRecordingEnded(this.recorderId);
  }
}
