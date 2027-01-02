// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows a page of the library's one list, by the way this window has: a client that shows pages without a role switch, the web
 * frame, an older client's jump to a section of another app, or Ratio's own router. It opens and nothing else. Nothing moves
 * while the person is typing or input is unsaved, and a move nobody clicked waits until the answer was read aloud. Why a page
 * stayed is kept by run.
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
import { PAGE_SHOW_CHAT_ITSELF_PAGE, PAGE_SHOW_CHAT_PAGE, PAGE_SHOW_KEYS, PAGE_SHOW_OWN_ROLE, PAGE_SHOW_SECTIONS, PAGE_SHOW_WINDOW_PATHS } from '../../domain/constants/page-show.constants';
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
  private readonly notes = signal<ReadonlyMap<string, string>>(new Map());
  private readonly holds = new Set<(runId: string) => Promise<void> | null>();
  /** Counts the wishes: one that waited for the voice gives way to a later one. */
  private wishes = 0;

  constructor() {
    inject(KcShellBridgeService).onMessage((message) => this.answered(message));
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
    return this.way(wish, false) !== null;
  }

  /** Why the page of this run did not open, or null. */
  note(runId: string): string | null {
    return this.notes().get(runId) ?? null;
  }

  /** The apps the frame says are set up, or undefined where that is not known. */
  roles(): readonly string[] | undefined {
    return this.outside?.roles?.();
  }

  /** The voice of a page says until when a move must wait: a promise while it still reads the answer of that run. */
  holdFor(hold: (runId: string) => Promise<void> | null): () => void {
    this.holds.add(hold);
    return () => this.holds.delete(hold);
  }

  /** @returns Settles once the page was opened or the reason why not is noted */
  show(wish: PageWish, runId: string, byItself = false, heard = false): Promise<void> {
    const number = ++this.wishes;
    const held = byItself ? [...this.holds].map((hold) => hold(runId)).filter((wait) => wait !== null) : [];
    const move = (): void => {
      if (number === this.wishes) this.move(wish, runId, byItself, heard);
    };
    if (held.length > 0) return Promise.all(held).then(move);
    move();
    return Promise.resolve();
  }

  private move(wish: PageWish, runId: string, byItself: boolean, heard: boolean): void {
    const way = this.way(wish, byItself);
    if (way === null) return;
    if (byItself && this.typing()) return this.keep(runId, PAGE_SHOW_KEYS.stayed);
    if (this.unsaved()) return this.keep(runId, PAGE_SHOW_KEYS.unsaved);

    this.asked = { run: runId, wish };
    this.keep(runId, null);
    way();
    // A bar or chat window hands the page to the main window, which points the card out itself.
    const view = this.document.defaultView;
    if (view !== null && !this.showsByClient(view) && !this.outside?.chat) kcPointOut(this.document, `${wish.role}/${wish.page}`);
    // The conversation lives on in Ratio's own pages; only another app's page ends it, in the web frame.
    if (heard && wish.role !== PAGE_SHOW_OWN_ROLE && this.outside !== null && !this.outside.chat && !this.hosted()) {
      this.say(PAGE_SHOW_KEYS.conversationEnded);
    }
  }

  private keep(runId: string, key: string | null): void {
    this.notes.update((notes) => {
      const next = new Map(notes);
      if (key === null) next.delete(runId);
      else next.set(runId, key);
      return next;
    });
  }

  private answered(message: KcShellMessage): void {
    const asked = this.asked;
    if (asked === null) return;
    // A wish that was overtaken is answered as refused too: only the answer to the last one counts.
    if (message.type === KcShellMessageType.SHOW_RESULT) {
      if (message.role !== asked.wish.role || message.page !== asked.wish.page) return;
    } else if (message.type !== KcShellMessageType.OPEN_RESULT || message.role !== asked.wish.role) {
      return;
    }

    this.asked = null;
    if (message.type === KcShellMessageType.SHOW_RESULT && message.status === KcShellShowStatus.SHOWN) return;
    this.keep(asked.run, PAGE_SHOW_KEYS.failed);
  }

  private way({ role, page }: PageWish, byItself: boolean): Way | null {
    const view = this.document.defaultView;
    const address = kcShownAddress(role, page);
    const reach = this.reach();
    if (view === null || address === null || reach === 'None') return null;
    if (role !== PAGE_SHOW_OWN_ROLE && this.roles()?.includes(role) === false) return null;
    if (reach === 'Own' && role !== PAGE_SHOW_OWN_ROLE) return null;
    if (reach === 'Sections' && role !== PAGE_SHOW_OWN_ROLE && !PAGE_SHOW_SECTIONS.includes(page)) return null;

    const query = `?role=${role}&page=${page}`;
    if (this.showsByClient(view)) return () => view.location.assign(KC_SHELL_SHOW_PATH + query);

    const outside = this.outside;
    if (outside !== null && this.framed(view)) {
      const chatPage = byItself ? PAGE_SHOW_CHAT_ITSELF_PAGE : PAGE_SHOW_CHAT_PAGE;
      if (outside.chat) return () => outside.chat!.open(chatPage, `${role}/${page}`);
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
