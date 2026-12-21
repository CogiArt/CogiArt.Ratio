// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Frame of every signed-in page: header on top, icon rail on the left (Ratio and the memory; the settings at its foot), the page in the
 * main area and the footer below it. The main page "Ratio" is part of the frame, not a routed page: it stays mounted and is only
 * hidden while the memory or the settings show in the router outlet, so the owner's unsent words and a running run survive a visit to
 * another page (the old shell kept it the same way). A request from outside the shell to open the settings at a section (the speech
 * hint of the library's bar) navigates to the settings. Hosted in the client shell (KcShellHostService), the frame renders only the
 * content area: the client shell owns header, navigation and footer.
 * @param onMainPage - True while the router shows the main page
 */
import { ChangeDetectionStrategy, Component, computed, effect, inject, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterOutlet } from '@angular/router';
import { KcShellHostService } from '@cogiart/common/core';
import { filter, map } from 'rxjs';
import { SettingsRequestService } from '../../../application/speech/settings-request.service';
import { RATIO_URL, SETTINGS_SECTION_PARAMETER, SETTINGS_URL } from '../../../domain/constants/app-paths.constants';
import { SettingsSection } from '../../../domain/constants/settings-sections.constants';
import { MainPageComponent } from '../../workplace/main/main-page.component';
import { FooterComponent } from '../footer/footer.component';
import { HeaderComponent } from '../header/header.component';
import { NAV_BOTTOM_ITEMS, NAV_ITEMS } from '../nav/nav-items.constants';
import { NavComponent } from '../nav/nav.component';

const PATH_END = /[?#]/;

@Component({
  selector: 'ratio-shell',
  imports: [FooterComponent, HeaderComponent, NavComponent, RouterOutlet, MainPageComponent],
  templateUrl: './shell.component.html',
  styleUrl: './shell.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShellComponent {
  protected readonly host = inject(KcShellHostService);
  private readonly router = inject(Router);
  private readonly settingsRequests = inject(SettingsRequestService);

  protected readonly navItems = NAV_ITEMS;
  protected readonly navBottomItems = NAV_BOTTOM_ITEMS;
  private readonly url = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map(() => this.router.url),
    ),
    { initialValue: this.router.url },
  );
  protected readonly onMainPage = computed(() => this.url().split(PATH_END)[0] === RATIO_URL);

  constructor() {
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

  protected openSettings(section: SettingsSection): void {
    void this.router.navigate([SETTINGS_URL], { queryParams: { [SETTINGS_SECTION_PARAMETER]: section } });
  }
}
