// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Frame of every signed-in page: the library's app frame (header with the round brain logo, the search over the conversations, their
 * filter, the bell and the sign-out; the icon rail with the conversations and the memory above and profile and settings at its foot;
 * the footer with the source code link) around the page. The overview, settings and profile show no search and no filter; the logo leads to the overview.
 * The main page starts with the list of conversations; the address parameter "conversation" opens one (the current one, or a finished
 * other one). A conversation that works or waits when the app starts is opened at once (decided by the first answer of the list; a failed
 * first read opens the current conversation and stays there), and the bell counts only real states
 * (waiting cards, apps to check, what is missing before the next request).
 * From another page the conversations' place in the rail leads back to the conversation left open there, and says so, as long as the list
 * still holds it; on the main page it leads to the list. It is kept in memory only and forgotten at sign-out.
 * The memory's place in the rail carries the number of suggestions that wait for the owner (MemoryService): read when the frame starts,
 * when the window becomes visible, on every signal of the other windows about the conversation, when the main page says the memory may
 * hold new ones and, inside a frame around several apps, with its looks, though by them at most every 30 seconds; emptied at sign-out.
 * As the main window it listens to the client shell, so that a jump from another app's settings or profile reaches Ratio's page. The main page "Ratio" is part of the frame, not a routed page: it stays
 * mounted and only its content is hidden while the memory or the settings show in the router outlet, so the owner's unsent words and a
 * running run survive a visit to another page. Its input bar stays on every page, with room below the content (barSpace), not in the
 * client shell. A request from outside the shell to open the settings at a section (the speech hint of the library's
 * bar) navigates to the settings. A sign-out is announced to the other windows (the event only) and leads to the sign-in page; with the
 * owner still signed in after it, or when nobody knows, the page stays and a message says that it did not work. The frame
 * shows the open security notices above every page and is the same inside the client shell; only the main page then leaves out its request input.
 * Where the owner signs in at the house, profile and settings in the rail lead to its shared pages, the frame names Ratio's own sections to
 * it, and the rail shows the owner's picture from there.
 * @param onMainPage - True while the router shows the main page
 * @param readiness - What is missing before the next request, read when the main page shows, becomes visible or a run ends, and
 *   every few seconds while something is missing
 * @param noticesOpen - True while the notices above an open conversation are unfolded; on a phone they are one line until then
 * @param signingOut - True while the sign-out is on its way; a second click does nothing
 */
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, linkedSignal, signal, untracked } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterOutlet } from '@angular/router';
import { KcLinkedPictureService } from '@cogiart/common/app-link';
import { KcOwnerNoticesComponent, SessionStateName, SessionStateService } from '@cogiart/common/auth';
import { KcBarRole } from '@cogiart/common/bar';
import { KcLinkedRefreshService, KcShellHostService } from '@cogiart/common/core';
import { KcAppFrameComponent, KcElsewhereService, KcFrameFilterOption, KcFrameLink, KcFramePage, KcSectionJumpService } from '@cogiart/common/frame';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { filter, finalize, map, merge } from 'rxjs';
import { ConversationsStore } from '../../../application/conversations/conversations.store';
import { OpeningHoldService } from '../../../application/conversations/opening-hold.service';
import { recheckWhile } from '../../../application/runs/recheck-while.helper';
import { ReadinessService } from '../../../application/runs/readiness.service';
import { MemoryService } from '../../../application/memory/memory.service';
import { ConversationChannelService } from '../../../application/panel/conversation-channel.service';
import { SettingsRequestService } from '../../../application/speech/settings-request.service';
import {
  CONVERSATION_PARAMETER,
  ConversationFilter,
  ConversationView,
  CURRENT_CONVERSATION,
  FILTER_KEYS,
  SEARCH_PLACEHOLDER_KEY,
} from '../../../domain/constants/conversation.constants';
import { isUnfinished, isWaiting } from '../../../domain/helpers/conversation-card.helper';
import { conversationsToCheck } from '../../../domain/helpers/overview.helper';
import { ConversationOverview } from '../../../domain/models/conversations/conversation-overview.interface';
import { LOGIN_URL, OVERVIEW_URL, PROFILE_URL, RATIO_URL, SETTINGS_SECTION_PARAMETER, SETTINGS_URL } from '../../../domain/constants/app-paths.constants';
import { SettingsSection } from '../../../domain/constants/settings-sections.constants';
import { PAGE_VISIBLE } from '../../../domain/constants/bar-page.constants';
import { ConnectionNotice } from '../../../domain/models/runs/connection-notice.interface';
import { toSourceCodeUrl } from '../../../domain/helpers/source-code-url.helper';
import { BUILD_INFO_VALUE } from '../../../../build-info';
import { MainPageComponent } from '../../workplace/main/main-page.component';
import { ToastService } from '../../toast/toast.service';
import { AttentionPanelComponent } from './attention-panel/attention-panel.component';
import { FRAME_SETTINGS_SECTIONS } from './settings-sections.constants';
import { BACK_TO_CONVERSATION_KEY, MAIN_PAGE_ID, MEMORY_PAGE_ID, SHELL_APP_NAME_KEY, SHELL_PAGES, SHELL_SOURCE_LABEL_KEY, SHELL_SOURCE_LINK_ID } from './shell-pages.constants';

const PATH_END = /[?#]/;
const SIGNED_IN: SessionStateName = 'SignedIn';
const SIGN_OUT_FAILED_KEY = 'ratio.sign-out.failed';

@Component({
  selector: 'ratio-shell',
  imports: [KcAppFrameComponent, KcOwnerNoticesComponent, RouterOutlet, MainPageComponent, AttentionPanelComponent, TranslateModule],
  templateUrl: './shell.component.html',
  styleUrl: './shell.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:visibilitychange)': 'onVisibilityChange()' },
})
export class ShellComponent {
  private readonly router = inject(Router);
  private readonly document = inject(DOCUMENT);
  private readonly settingsRequests = inject(SettingsRequestService);

  private readonly session = inject(SessionStateService);
  private readonly channel = inject(ConversationChannelService);
  private readonly memory = inject(MemoryService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly texts = toSignal<Record<string, string>>(
    this.translate.stream([
      SHELL_APP_NAME_KEY,
      SHELL_SOURCE_LABEL_KEY,
      SEARCH_PLACEHOLDER_KEY,
      BACK_TO_CONVERSATION_KEY,
      ...Object.values(FILTER_KEYS),
      ...SHELL_PAGES.map((page) => page.labelKey),
      ...FRAME_SETTINGS_SECTIONS.map((section) => section.labelKey),
    ]),
  );

  protected readonly logoLabel = computed(() => this.text(SHELL_APP_NAME_KEY));
  protected readonly pages = computed<readonly KcFramePage[]>(() =>
    SHELL_PAGES.map(({ id, path, labelKey, icon, symbol }) => {
      const back = id === MAIN_PAGE_ID ? this.backTo() : null;
      return {
        id,
        path: back === null ? path : `${path}?${CONVERSATION_PARAMETER}=${encodeURIComponent(back)}`,
        icon,
        symbol,
        label: this.text(back === null ? labelKey : BACK_TO_CONVERSATION_KEY),
        count: id === MEMORY_PAGE_ID ? this.memory.openSuggestions() : undefined,
      };
    }),
  );
  protected readonly footerLinks = computed<readonly KcFrameLink[]>(() => [
    { id: SHELL_SOURCE_LINK_ID, label: this.text(SHELL_SOURCE_LABEL_KEY), href: toSourceCodeUrl(BUILD_INFO_VALUE.buildKey) },
  ]);
  protected readonly settingsSections = computed(() =>
    FRAME_SETTINGS_SECTIONS.map(({ id, labelKey, path, fragment }) => ({ id, path, fragment, label: this.text(labelKey) })),
  );
  private readonly linkedPicture = inject(KcLinkedPictureService);
  protected readonly hosted = inject(KcShellHostService).isHosted;
  protected readonly profilePicture = this.linkedPicture.url;
  protected readonly role = KcBarRole.CONDUCT;
  protected readonly startPath = OVERVIEW_URL;
  readonly signingOut = signal(false);
  protected readonly noticesOpen = signal(false);
  private readonly readinessService = inject(ReadinessService);
  protected readonly readiness = signal<readonly ConnectionNotice[] | null>(null);
  private readonly url = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map(() => this.router.url),
    ),
    { initialValue: this.router.url },
  );
  protected readonly path = computed(() => this.url().split(PATH_END)[0]);
  protected readonly onMainPage = computed(() => this.path() === RATIO_URL);
  /** Inside a frame the house hides the bar on the settings. */
  protected readonly barHidden = computed(() => this.elsewhere.inFrame && this.path() === SETTINGS_URL);
  protected readonly searchShown = computed(() => ![OVERVIEW_URL, SETTINGS_URL, PROFILE_URL].includes(this.path()));

  protected readonly store = inject(ConversationsStore);
  private readonly openingHold = inject(OpeningHoldService);
  private readonly elsewhere = inject(KcElsewhereService);
  private readonly requested = computed(() => {
    const parameter = this.router.parseUrl(this.url()).queryParams[CONVERSATION_PARAMETER];
    return typeof parameter === 'string' ? parameter : null;
  });
  /** The conversation the main page showed when it was left, or null where it showed the list. */
  private readonly leftOpen = linkedSignal<{ main: boolean; requested: string | null }, string | null>({
    source: () => ({ main: this.onMainPage(), requested: this.requested() }),
    computation: ({ main, requested }, previous) => (main ? requested : (previous?.value ?? null)),
  });
  private readonly backTo = computed(() => {
    const left = this.leftOpen();
    if (this.onMainPage() || left === null) return null;
    return this.store.conversations().some((item) => (left === CURRENT_CONVERSATION ? item.current : item.id === left)) ? left : null;
  });
  protected readonly view = computed<ConversationView>(() => {
    const requested = this.requested();
    if (requested === null) return 'list';
    if (requested === CURRENT_CONVERSATION) return 'current';
    return this.store.conversations().some((item) => item.id === requested && item.current) ? 'current' : 'past';
  });
  protected readonly pastId = computed(() => this.requested() ?? CURRENT_CONVERSATION);
  protected readonly searchPlaceholder = computed(() => this.text(SEARCH_PLACEHOLDER_KEY));
  protected readonly filterOptions = computed<readonly KcFrameFilterOption[]>(() =>
    Object.entries(FILTER_KEYS).map(([value, key]) => ({ value, label: this.text(key) })),
  );
  protected readonly waiting = computed(() => this.store.conversations().filter(isWaiting));
  protected readonly toCheck = computed(() => conversationsToCheck(this.store.conversations()));
  protected readonly notificationCount = computed(() => this.waiting().length + this.toCheck().length + (this.readiness()?.length ?? 0));
  protected readonly notificationsOpen = signal(false);
  private firstList = true;

  constructor() {
    inject(KcSectionJumpService).start();
    const linkedChecks = inject(KcLinkedRefreshService).revision;
    effect(() => {
      linkedChecks();
      untracked(() => this.linkedPicture.load());
    });
    this.store.load();
    this.memory.forgetOpen();
    this.memory.recountOpen();
    merge(this.channel.accepted, this.channel.cardWaiting, this.channel.cardSettled, this.channel.cleared)
      .pipe(takeUntilDestroyed())
      .subscribe(() => {
        this.store.load();
        this.memory.recountOpen();
      });
    this.channel.signedOut.pipe(takeUntilDestroyed()).subscribe(() => this.forget());
    this.elsewhere.looks
      .pipe(takeUntilDestroyed())
      .subscribe(() => {
        this.store.load(true);
        this.memory.recountOnLook();
      });
    effect(() => {
      const main = this.onMainPage();
      this.view();
      untracked(() => {
        if (main || this.readiness() === null) this.refreshReadiness();
      });
    });
    recheckWhile(
      computed(() => this.readiness()?.length !== 0),
      () => this.recheckReadiness(),
    );
    effect(() => {
      if (this.onMainPage() && this.requested() === null) untracked(() => this.store.load());
    });
    effect(() => {
      if (this.store.loaded() || this.store.failed()) untracked(() => this.followFirstList());
    });
    effect(() => {
      const section = this.settingsRequests.requested();
      if (section !== null) {
        untracked(() => {
          this.openSettings(section);
          this.settingsRequests.clear();
        });
      }
    });
  }

  protected recountSuggestions(): void {
    this.memory.recountOpen();
  }

  private forget(): void {
    this.leftOpen.set(null);
    this.store.reset();
    this.memory.forgetOpen();
  }

  protected refreshReadiness(): void {
    this.readinessService.read().subscribe((notices) => this.readiness.set(notices));
  }

  /** A read that fails, for example while the server restarts, changes nothing: the next one tells. */
  private recheckReadiness(): void {
    this.readinessService.read(true).subscribe((notices) => {
      if (notices !== null) this.readiness.set(notices);
    });
  }

  protected onVisibilityChange(): void {
    if (this.document.visibilityState !== PAGE_VISIBLE) return;
    this.store.load();
    this.memory.recountOpen();
    if (this.onMainPage()) this.refreshReadiness();
  }

  protected search(query: string): void {
    this.store.query.set(query);
    this.showList();
  }

  protected chooseFilter(value: string): void {
    this.store.filter.set(value as ConversationFilter);
    this.showList();
  }

  protected openConversation(conversation: ConversationOverview): void {
    this.notificationsOpen.set(false);
    this.openingHold.hold();
    void this.openView(conversation.current ? CURRENT_CONVERSATION : conversation.id).then((opened) => {
      if (opened) this.openingHold.hold();
    });
  }

  /** A request accepted while the bar is hidden was sent before and must not lead away. */
  protected showAccepted(): void {
    if (this.barHidden()) return;
    void this.openView(CURRENT_CONVERSATION);
  }

  private openView(conversation: string): Promise<boolean> {
    return this.router.navigate([RATIO_URL], { queryParams: { [CONVERSATION_PARAMETER]: conversation } });
  }

  protected openNotifications(): void {
    this.store.load();
    this.refreshReadiness();
  }

  private showList(): void {
    if (!this.onMainPage() || this.requested() !== null) void this.router.navigateByUrl(RATIO_URL);
  }

  private followFirstList(): void {
    if (!this.firstList) return;
    this.firstList = false;
    if (this.path() !== RATIO_URL || this.requested() !== null) return;
    if (!this.store.loaded() || this.store.conversations().some((item) => item.current && isUnfinished(item))) {
      void this.router.navigate([RATIO_URL], { queryParams: { [CONVERSATION_PARAMETER]: CURRENT_CONVERSATION }, replaceUrl: true });
    }
  }

  protected signOut(): void {
    if (this.signingOut()) return;
    this.signingOut.set(true);
    this.session
      .signOut()
      .pipe(finalize(() => this.signingOut.set(false)))
      .subscribe((after) => {
        if (after === null || after.state === SIGNED_IN) {
          this.toast.showError(this.translate.instant(SIGN_OUT_FAILED_KEY));
          return;
        }
        this.forget();
        this.channel.announceSignedOut();
        void this.router.navigateByUrl(LOGIN_URL);
      });
  }

  private text(key: string): string {
    return this.texts()?.[key] ?? key;
  }

  protected openSettings(section: SettingsSection): void {
    void this.router.navigate([SETTINGS_URL], { queryParams: { [SETTINGS_SECTION_PARAMETER]: section } });
  }
}
