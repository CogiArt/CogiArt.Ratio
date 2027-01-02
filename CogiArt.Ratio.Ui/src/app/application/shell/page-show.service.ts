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
import { inject, Injectable, Injector, signal } from '@angular/core';
import { Router } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { KC_SECTION_OPEN_PATH, KC_SHELL_SHOW_PATH, KC_SHOWN_PAGES, KcShellBridgeService, KcShellHostService, KcShellMessage, KcShellMessageType, KcShellRoleName, KcShellShowStatus, kcPointOut, kcShellShowsPages, kcShellSwitchesRole, kcShownAddress } from '@cogiart/common/core';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { PAGE_SHOW_CHAT_PAGE, PAGE_SHOW_KEYS, PAGE_SHOW_OWN_ROLE, PAGE_SHOW_SECTIONS, PAGE_SHOW_WINDOW_PATHS } from '../../domain/constants/page-show.constants';
import { UNSAVED_MARKER_SELECTOR } from '../../domain/constants/section-outline.constants';
import { PageReach } from '../../domain/models/runs/page-reach.type';
import { PageWish } from '../../domain/models/runs/page-wish.interface';

type Way = () => void;

@Injectable({ providedIn: 'root' })
export class PageShowService {
  private readonly outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  private readonly hosted = inject(KcShellHostService).isHosted;
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly document = inject(DOCUMENT);

  private asked: { run: string; wish: PageWish } | null = null;
  private readonly refusedRuns = signal<ReadonlySet<string>>(new Set());
  /** The runs whose page the client said it could not show. */
  readonly failed = this.refusedRuns.asReadonly();

  constructor() {
    inject(KcShellBridgeService).onMessage((message) => this.note(message));
  }

  /** What this window can show; it goes with every message, so that nothing is promised that cannot happen. */
  reach(): PageReach {
    const view = this.document.defaultView;
    if (view === null) return 'None';
    if (this.showsByClient(view) || this.framed(view)) return 'All';
    if (PAGE_SHOW_WINDOW_PATHS.includes(view.location.pathname)) return 'None';
    return this.hosted() && kcShellSwitchesRole(view) ? 'Sections' : 'Own';
  }

  offered(wish: PageWish): boolean {
    return this.way(wish) !== null;
  }

  show(wish: PageWish, runId: string, byItself = false, heard = false): void {
    const way = this.way(wish);
    if (way === null || (byItself && this.typing())) return;
    if (this.unsaved()) {
      this.say(PAGE_SHOW_KEYS.unsaved);
      return;
    }

    this.asked = { run: runId, wish };
    this.refusedRuns.update((runs) => new Set([...runs].filter((run) => run !== runId)));
    way();
    // A bar or chat window hands the page to the main window, which points the card out itself.
    const view = this.document.defaultView;
    if (view !== null && !this.showsByClient(view) && !this.outside?.chat) kcPointOut(this.document, `${wish.role}/${wish.page}`);
    if (heard && this.outside !== null && !this.hosted()) this.say(PAGE_SHOW_KEYS.conversationEnded);
  }

  private note(message: KcShellMessage): void {
    const asked = this.asked;
    // A wish that was overtaken is answered as refused too: only the answer to the last one counts.
    const refused =
      (message.type === KcShellMessageType.SHOW_RESULT &&
        message.status === KcShellShowStatus.REFUSED &&
        message.role === asked?.wish.role &&
        message.page === asked.wish.page) ||
      message.type === KcShellMessageType.OPEN_RESULT;
    if (!refused || asked === null) return;
    const run = asked.run;
    this.asked = null;
    this.refusedRuns.update((runs) => new Set([...runs, run]));
  }

  private way({ role, page }: PageWish): Way | null {
    const view = this.document.defaultView;
    const address = kcShownAddress(role, page);
    const reach = this.reach();
    if (view === null || address === null || reach === 'None') return null;
    if (reach === 'Own' && role !== PAGE_SHOW_OWN_ROLE) return null;
    if (reach === 'Sections' && role !== PAGE_SHOW_OWN_ROLE && !PAGE_SHOW_SECTIONS.includes(page)) return null;

    const query = `?role=${role}&page=${page}`;
    if (this.showsByClient(view)) return () => view.location.assign(KC_SHELL_SHOW_PATH + query);

    const outside = this.outside;
    if (outside !== null && this.framed(view)) {
      if (outside.chat) return () => outside.chat!.open(PAGE_SHOW_CHAT_PAGE, `${role}/${page}`);
      return () => {
        view.history.pushState(null, '', address);
        view.dispatchEvent(new PopStateEvent('popstate', { state: null }));
      };
    }

    if (role === PAGE_SHOW_OWN_ROLE) {
      const own = KC_SHOWN_PAGES[role as KcShellRoleName][page];
      return () => void this.router.navigateByUrl(`/${own}`);
    }

    return () => view.location.assign(`${KC_SECTION_OPEN_PATH}${query}&top=0`);
  }

  private showsByClient(view: Window): boolean {
    return this.hosted() && kcShellShowsPages(view);
  }

  /** The web frame, and the main window of a client's frame: there the page changes by its own address, the client keeps the role. */
  private framed(view: Window): boolean {
    return this.outside !== null && (!this.hosted() || !PAGE_SHOW_WINDOW_PATHS.includes(view.location.pathname));
  }

  private typing(): boolean {
    const field = this.document.activeElement;
    return (field instanceof HTMLTextAreaElement || field instanceof HTMLInputElement) && field.value.trim() !== '';
  }

  private unsaved(): boolean {
    return (this.outside?.othersUnsaved() ?? false) || this.document.querySelector(UNSAVED_MARKER_SELECTOR) !== null;
  }

  private say(key: string): void {
    this.outside?.toast({ kind: 'hint', text: this.injector.get(TranslateService).instant(key) as string });
  }
}
