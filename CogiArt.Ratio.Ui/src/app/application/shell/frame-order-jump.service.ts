// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A move to an order of Dictor inside the page that shows several apps: the address of the window changes and the page's router
 * follows, so nothing is loaded anew and nothing else of an address is taken than the checked order id. Offered only where Ratio
 * runs inside such a page: not inside the client shell, and not in that page's chat window, whose address belongs to the chat.
 * @param orderId - The id of the order, a GUID in canonical lower-case form
 */
import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';
import { KcShellHostService } from '@cogiart/common/core';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { DICTOR_ORDER_PATH_PATTERN, DICTOR_ORDER_PATH_PREFIX, FRAME_DICTOR_BASE } from '../../domain/constants/run.constants';

@Injectable({ providedIn: 'root' })
export class FrameOrderJumpService {
  private readonly outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  private readonly hosted = inject(KcShellHostService).isHosted;
  private readonly view = inject(DOCUMENT).defaultView;

  offered(): boolean {
    return this.outside !== null && this.outside.chat === undefined && !this.hosted() && this.view !== null;
  }

  /** @returns False when nothing was done: not inside such a page, or the id has another form */
  open(orderId: string): boolean {
    const page = DICTOR_ORDER_PATH_PREFIX + orderId;
    if (!this.offered() || !DICTOR_ORDER_PATH_PATTERN.test(page)) {
      return false;
    }

    this.view!.history.pushState(null, '', FRAME_DICTOR_BASE + page);
    this.view!.dispatchEvent(new PopStateEvent('popstate', { state: null }));
    return true;
  }
}
