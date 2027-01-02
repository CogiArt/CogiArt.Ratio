// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows a page of the library's one list, by the way this window has: a client that shows pages without a role switch, the web
 * frame, an older client's jump to a section of another app, or Ratio's own router. It opens and nothing else. Nothing moves
 * while the person is typing or input is unsaved.
 * @param wish - The page a run names
 * @param byItself - True when no click asked for it
 * @param heard - True when the message of the run was spoken
 */
import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';
import { Router } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { KC_SECTION_OPEN_PATH, KC_SHELL_SHOW_PATH, KC_SHOWN_PAGES, KcShellHostService, KcShellRoleName, kcShellShowsPages, kcShellSwitchesRole, kcShownAddress } from '@cogiart/common/core';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { PAGE_SHOW_CHAT_PAGE, PAGE_SHOW_KEYS, PAGE_SHOW_OWN_ROLE, PAGE_SHOW_SECTIONS, PAGE_SHOW_WINDOW_PATHS } from '../../domain/constants/page-show.constants';
import { UNSAVED_MARKER_SELECTOR } from '../../domain/constants/section-outline.constants';
import { PageWish } from '../../domain/models/runs/page-wish.interface';

type Way = () => void;

@Injectable({ providedIn: 'root' })
export class PageShowService {
  private readonly outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  private readonly hosted = inject(KcShellHostService).isHosted;
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly document = inject(DOCUMENT);

  offered(wish: PageWish): boolean {
    return this.way(wish) !== null;
  }

  show(wish: PageWish, byItself = false, heard = false): void {
    const way = this.way(wish);
    if (way === null || (byItself && this.typing())) return;
    if (this.unsaved()) {
      this.say(PAGE_SHOW_KEYS.unsaved);
      return;
    }

    way();
    if (heard && this.outside !== null && !this.hosted()) this.say(PAGE_SHOW_KEYS.conversationEnded);
  }

  private way({ role, page }: PageWish): Way | null {
    const view = this.document.defaultView;
    const address = kcShownAddress(role, page);
    if (view === null || address === null) return null;

    const query = `?role=${role}&page=${page}`;
    if (this.hosted() && kcShellShowsPages(view)) return () => view.location.assign(KC_SHELL_SHOW_PATH + query);

    const outside = this.outside;
    if (outside !== null && !this.hosted()) {
      if (outside.chat) return () => outside.chat!.open(PAGE_SHOW_CHAT_PAGE, `${role}/${page}`);
      return () => {
        view.history.pushState(null, '', address);
        view.dispatchEvent(new PopStateEvent('popstate', { state: null }));
      };
    }

    if (PAGE_SHOW_WINDOW_PATHS.includes(view.location.pathname)) return null;
    if (role === PAGE_SHOW_OWN_ROLE) {
      const own = KC_SHOWN_PAGES[role as KcShellRoleName][page];
      return () => void this.router.navigateByUrl(`/${own}`);
    }

    return this.hosted() && kcShellSwitchesRole(view) && PAGE_SHOW_SECTIONS.includes(page) ? () => view.location.assign(`${KC_SECTION_OPEN_PATH}${query}&top=0`) : null;
  }

  private typing(): boolean {
    const field = this.document.activeElement;
    return (field instanceof HTMLTextAreaElement || field instanceof HTMLInputElement) && field.value.trim() !== '';
  }

  private unsaved(): boolean {
    return (this.outside?.othersUnsaved() ?? false) || this.document.querySelector(UNSAVED_MARKER_SELECTOR) !== null;
  }

  private say(key: string): void {
    this.outside?.toast({ kind: 'hint', text: this.translate.instant(key) as string });
  }
}
