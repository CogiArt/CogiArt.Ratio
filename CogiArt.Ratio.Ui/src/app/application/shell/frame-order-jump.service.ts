// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A move to an order of Dictor inside the page that shows several apps: the address of the window changes and the page's router
 * follows, so nothing is loaded anew and nothing else of an address is taken than the checked order id. While another app of that
 * page holds unsaved input nothing moves and the page says so. That page's chat window keeps its address: it asks the main window
 * for the order, which guards its own input. Offered only where Ratio runs inside such a page, not inside the client shell.
 * @param orderId - The id of the order, a GUID in canonical lower-case form
 */
import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { KcShellHostService } from '@cogiart/common/core';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { DICTOR_ORDER_PATH_PATTERN, DICTOR_ORDER_PATH_PREFIX, DRAFT_NOT_OPENED_KEY, FRAME_CHAT_ORDER_PAGE, FRAME_DICTOR_BASE } from '../../domain/constants/run.constants';

@Injectable({ providedIn: 'root' })
export class FrameOrderJumpService {
  private readonly outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  private readonly hosted = inject(KcShellHostService).isHosted;
  private readonly view = inject(DOCUMENT).defaultView;
  private readonly translate = inject(TranslateService);

  offered(): boolean {
    return this.outside !== null && !this.hosted() && this.view !== null;
  }

  /** @returns False when this way does not exist: not inside such a page, or the id has another form */
  open(orderId: string): boolean {
    const page = DICTOR_ORDER_PATH_PREFIX + orderId;
    if (!this.offered() || !DICTOR_ORDER_PATH_PATTERN.test(page)) {
      return false;
    }

    const outside = this.outside!;
    if (outside.chat) {
      outside.chat.open(FRAME_CHAT_ORDER_PAGE, orderId);
      return true;
    }

    if (outside.othersUnsaved()) {
      outside.toast({ kind: 'hint', text: this.translate.instant(DRAFT_NOT_OPENED_KEY) as string });
      return true;
    }

    this.view!.history.pushState(null, '', FRAME_DICTOR_BASE + page);
    this.view!.dispatchEvent(new PopStateEvent('popstate', { state: null }));
    return true;
  }
}
