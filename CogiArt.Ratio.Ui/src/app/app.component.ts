// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Root of Ratio: it loads the session state of the library's Auth area and shows the setup card (no owner yet), the sign-in card
 * (signed out) or the shell with its three pages, the main page "Ratio", the memory page and the settings, plus a sign-out button (signed in); a load
 * that failed shows its text and a retry. Each time the owner is signed in, the server preferences load again.
 * The shell fills the window: the bar on top, the page below it scrolls on its own (the main page fills it and scrolls its
 * conversation itself). Confirmations and errors show as toasts (the toast host is mounted once, for every session state). A notice on the main page, or the speech hint of the bar, can open the settings at the section where the owner fixes it.
 * @param page - The page the shell shows while signed in
 * @param settingsSection - The settings section to bring into view when the settings open, or null
 */
import { ChangeDetectionStrategy, Component, computed, effect, inject, OnInit, signal, untracked } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { PreferenceSyncService } from '@cogiart/common/appearance';
import { KcSetupCardComponent, KcSignInCardComponent, SessionStateService } from '@cogiart/common/auth';
import { MainPageComponent } from './presentation/workplace/main/main-page.component';
import { MemoryPageComponent } from './presentation/workplace/memory/memory-page.component';
import { MAIN_PAGE, MEMORY_PAGE, RatioPage, SETTINGS_PAGE } from './domain/constants/app-paths.constants';
import { SettingsSection } from './domain/constants/settings-sections.constants';
import { SettingsRequestService } from './application/speech/settings-request.service';
import { ToastHostComponent } from './presentation/toast/toast-host/toast-host.component';
import { SettingsPageComponent } from './presentation/workplace/settings/settings-page.component';

@Component({
  selector: 'ratio-root',
  imports: [TranslateModule, MainPageComponent, MemoryPageComponent, SettingsPageComponent, ToastHostComponent, KcSetupCardComponent, KcSignInCardComponent],
  templateUrl: './app.component.html',
  styleUrl: './app.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AppComponent implements OnInit {
  protected readonly session = inject(SessionStateService);
  protected readonly page = signal<RatioPage>(MAIN_PAGE);
  protected readonly settingsSection = signal<SettingsSection | null>(null);
  protected readonly mainPage = MAIN_PAGE;
  protected readonly memoryPage = MEMORY_PAGE;
  protected readonly settingsPage = SETTINGS_PAGE;
  private readonly preferences = inject(PreferenceSyncService);
  private readonly settingsRequests = inject(SettingsRequestService);
  private readonly signedIn = computed(() => this.session.state()?.state === 'SignedIn');

  constructor() {
    effect(() => {
      if (this.signedIn()) this.preferences.load();
    });

    effect(() => {
      const section = this.settingsRequests.requested();
      if (section !== null && this.signedIn()) {
        untracked(() => {
          this.openSettings(section);
          this.settingsRequests.clear();
        });
      }
    });
  }

  ngOnInit(): void {
    this.reload();
  }

  protected show(page: RatioPage): void {
    this.settingsSection.set(null);
    this.page.set(page);
  }

  protected openSettings(section: SettingsSection): void {
    this.show(SETTINGS_PAGE);
    this.settingsSection.set(section);
  }

  protected reload(): void {
    this.session.load().subscribe();
  }

  protected signOut(): void {
    this.session.signOut().subscribe();
  }
}
