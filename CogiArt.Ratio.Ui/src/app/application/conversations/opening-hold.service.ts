// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Blocks, for CARD_HOLD_MS after a conversation was opened from the list or the bell, the buttons the second click of a double-click
 * could land on: New conversation, the hosted Cancel, Allow and Decline and the memory's Keep, Reject and Undo. It holds also when the
 * opened conversation was already shown.
 * @param held - True for a short time after an opening
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { CARD_HOLD_MS } from '../../domain/constants/run.constants';

@Injectable({ providedIn: 'root' })
export class OpeningHoldService {
  private timer: ReturnType<typeof setTimeout> | undefined;
  private readonly holding = signal(false);

  readonly held = this.holding.asReadonly();

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  hold(): void {
    clearTimeout(this.timer);
    this.holding.set(true);
    this.timer = setTimeout(() => this.holding.set(false), CARD_HOLD_MS);
  }
}
