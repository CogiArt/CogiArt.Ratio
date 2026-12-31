// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A move to an entry of another app (an order of Dictor, a note of Auditus) inside the page that shows several apps: the address of the
 * window changes and the page's router follows, so nothing is loaded anew and nothing else of an address is taken than the checked id.
 * While another app of that page holds unsaved input nothing moves and the page says so. That page's chat window keeps its address: it
 * asks the main window for the page, which guards its own input. Offered only
 * where Ratio runs inside such a page, not inside the client shell.
 * @param id - The id of the entry, a GUID in canonical lower-case form
 * @param page - Which app's page shows it
 */
import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { KcShellHostService } from '@cogiart/common/core';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { DICTOR_ORDER_PAGE, DRAFT_NOT_OPENED_KEY } from '../../domain/constants/run.constants';
import { AppPage } from '../../domain/models/runs/app-page.interface';

@Injectable({ providedIn: 'root' })
export class FrameItemJumpService {
  private readonly outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  private readonly hosted = inject(KcShellHostService).isHosted;
  private readonly view = inject(DOCUMENT).defaultView;
  private readonly translate = inject(TranslateService);

  offered(): boolean {
    return this.outside !== null && !this.hosted() && this.view !== null;
  }

  /** @returns False when this way does not exist: not inside such a page, or another form of id */
  open(id: string, page: AppPage = DICTOR_ORDER_PAGE): boolean {
    const path = page.prefix + id;
    if (!this.offered() || !page.pattern.test(path)) {
      return false;
    }

    const outside = this.outside!;
    if (outside.chat) {
      outside.chat.open(page.chatPage, id);
      return true;
    }

    if (outside.othersUnsaved()) {
      outside.toast({ kind: 'hint', text: this.translate.instant(DRAFT_NOT_OPENED_KEY) as string });
      return true;
    }

    this.view!.history.pushState(null, '', page.frameBase + path);
    this.view!.dispatchEvent(new PopStateEvent('popstate', { state: null }));
    return true;
  }
}
