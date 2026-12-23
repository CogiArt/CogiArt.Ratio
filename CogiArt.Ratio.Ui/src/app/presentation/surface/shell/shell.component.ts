// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Frame of every signed-in page: the library's app frame (header with the round brain logo and the sign-out, the icon rail with Ratio
 * and the memory above and profile and settings at its foot, the footer with the source code link) around the page. Ratio has no
 * search, filter or notifications, so the frame shows none.
 * As the main window it listens to the client shell, so that a jump from another app's settings or profile reaches Ratio's page. The main page "Ratio" is part of the frame, not a routed page: it stays
 * mounted and is only hidden while the memory or the settings show in the router outlet, so the owner's unsent words and a running run
 * survive a visit to another page. A request from outside the shell to open the settings at a section (the speech hint of the library's
 * bar) navigates to the settings. A sign-out is announced to the other windows (the event only) and leads to the sign-in page. The frame
 * is the same inside the client shell; only the main page then leaves out its request input.
 * @param onMainPage - True while the router shows the main page
 * @param readiness - What is missing before the next request, read when the main page shows, becomes visible or a run ends
 * @param signingOut - True while the sign-out is on its way; a second click does nothing
 */
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterOutlet } from '@angular/router';
import { SessionStateName, SessionStateService } from '@cogiart/common/auth';
import { KcBarRole } from '@cogiart/common/bar';
import { KcAppFrameComponent, KcFrameLink, KcFramePage, KcSectionJumpService } from '@cogiart/common/frame';
import { TranslateService } from '@ngx-translate/core';
import { filter, finalize, map } from 'rxjs';
import { ReadinessService } from '../../../application/runs/readiness.service';
import { ConversationChannelService } from '../../../application/panel/conversation-channel.service';
import { SettingsRequestService } from '../../../application/speech/settings-request.service';
import { LOGIN_URL, RATIO_URL, SETTINGS_SECTION_PARAMETER, SETTINGS_URL } from '../../../domain/constants/app-paths.constants';
import { SettingsSection } from '../../../domain/constants/settings-sections.constants';
import { PAGE_VISIBLE } from '../../../domain/constants/bar-page.constants';
import { ConnectionNotice } from '../../../domain/models/runs/connection-notice.interface';
import { SOURCE_CODE_URL } from '../../../domain/constants/source-code.constants';
import { MainPageComponent } from '../../workplace/main/main-page.component';
import { SHELL_APP_NAME_KEY, SHELL_PAGES, SHELL_SOURCE_LABEL_KEY, SHELL_SOURCE_LINK_ID } from './shell-pages.constants';

const PATH_END = /[?#]/;
const SIGNED_IN: SessionStateName = 'SignedIn';

@Component({
  selector: 'ratio-shell',
  imports: [KcAppFrameComponent, RouterOutlet, MainPageComponent],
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
  private readonly texts = toSignal<Record<string, string>>(
    inject(TranslateService).stream([SHELL_APP_NAME_KEY, SHELL_SOURCE_LABEL_KEY, ...SHELL_PAGES.map((page) => page.labelKey)]),
  );

  protected readonly logoLabel = computed(() => this.text(SHELL_APP_NAME_KEY));
  protected readonly pages = computed<readonly KcFramePage[]>(() =>
    SHELL_PAGES.map(({ id, path, labelKey, icon }) => ({ id, path, icon, label: this.text(labelKey) })),
  );
  protected readonly footerLinks = computed<readonly KcFrameLink[]>(() => [
    { id: SHELL_SOURCE_LINK_ID, label: this.text(SHELL_SOURCE_LABEL_KEY), href: SOURCE_CODE_URL },
  ]);
  protected readonly role = KcBarRole.CONDUCT;
  protected readonly startPath = RATIO_URL;
  readonly signingOut = signal(false);
  private readonly readinessService = inject(ReadinessService);
  protected readonly readiness = signal<readonly ConnectionNotice[] | null>(null);
  private readonly url = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map(() => this.router.url),
    ),
    { initialValue: this.router.url },
  );
  protected readonly onMainPage = computed(() => this.url().split(PATH_END)[0] === RATIO_URL);

  constructor() {
    inject(KcSectionJumpService).start();
    effect(() => {
      if (this.onMainPage()) untracked(() => this.refreshReadiness());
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

  protected refreshReadiness(): void {
    this.readinessService.read().subscribe((notices) => this.readiness.set(notices));
  }

  protected onVisibilityChange(): void {
    if (this.onMainPage() && this.document.visibilityState === PAGE_VISIBLE) this.refreshReadiness();
  }

  protected signOut(): void {
    if (this.signingOut()) return;
    this.signingOut.set(true);
    this.session
      .signOut()
      .pipe(finalize(() => this.signingOut.set(false)))
      .subscribe(() => {
        if (this.session.state()?.state !== SIGNED_IN) this.channel.announceSignedOut();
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
