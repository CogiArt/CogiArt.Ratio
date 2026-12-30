// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether another window reads aloud right now, as it announced it on the conversation channel. It counts until that window says it
 * stopped, at most OTHER_SPEAKING_TIMEOUT_MS after the start (a closed window says nothing).
 * @param active - True while another window speaks
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { OTHER_SPEAKING_TIMEOUT_MS } from '../../domain/constants/spoken-conversation.constants';
import { ConversationChannelService } from '../panel/conversation-channel.service';

@Injectable({ providedIn: 'root' })
export class OtherSpeakingService {
  private readonly value = signal(false);
  private timer: ReturnType<typeof setTimeout> | undefined;
  readonly active = this.value.asReadonly();

  constructor() {
    const channel = inject(ConversationChannelService);
    channel.speaking.pipe(takeUntilDestroyed()).subscribe(() => this.begin());
    channel.speakingEnded.pipe(takeUntilDestroyed()).subscribe(() => this.end());
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  private begin(): void {
    clearTimeout(this.timer);
    this.value.set(true);
    this.timer = setTimeout(() => this.end(), OTHER_SPEAKING_TIMEOUT_MS);
  }

  private end(): void {
    clearTimeout(this.timer);
    this.value.set(false);
  }
}
