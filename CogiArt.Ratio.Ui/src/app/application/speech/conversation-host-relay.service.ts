// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The ConversationHost the library's controller of a composer injects: it passes everything on to the host of the page that shows
 * the composer. A composer without a page host sends nothing and is never busy.
 * @param target - The host of the page, or null
 */
import { computed, Injectable, signal } from '@angular/core';
import { ConversationHost, ConversationTurn } from '@cogiart/common/speech';

@Injectable()
export class ConversationHostRelayService implements ConversationHost {
  private readonly target = signal<ConversationHost | null>(null);

  readonly connected = computed(() => this.target() !== null);
  readonly busy = computed(() => this.target()?.busy() ?? false);
  readonly cardOpen = computed(() => this.target()?.cardOpen() ?? false);

  connect(host: ConversationHost | null): void {
    this.target.set(host);
  }

  send(turn: ConversationTurn): boolean {
    return this.target()?.send(turn) ?? false;
  }

  stopRun(): void {
    this.target()?.stopRun();
  }
}
