// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The same-origin BroadcastChannel between the input bar and the chat panel: posts a message and reports what other windows post (a
 * channel never hears its own posts). Where the browser has no BroadcastChannel, posting does nothing and nothing is heard.
 */
import { DestroyRef, inject, Injectable } from '@angular/core';
import { Observable, Subject } from 'rxjs';
import { CONVERSATION_CHANNEL } from '../../domain/constants/panel.constants';

@Injectable({ providedIn: 'root' })
export class ConversationBroadcastChannel {
  private readonly channel = typeof BroadcastChannel === 'undefined' ? null : new BroadcastChannel(CONVERSATION_CHANNEL);
  private readonly received = new Subject<unknown>();

  readonly messages: Observable<unknown> = this.received.asObservable();

  constructor() {
    if (this.channel !== null) {
      this.channel.onmessage = (event: MessageEvent<unknown>) => this.received.next(event.data);
    }
    inject(DestroyRef).onDestroy(() => this.channel?.close());
  }

  post(message: object): void {
    this.channel?.postMessage(message);
  }
}
