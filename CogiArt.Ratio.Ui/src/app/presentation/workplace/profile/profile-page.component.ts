// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Profile page of Ratio in the outline all apps share: the section for all apps holds the library's appearance card (colour scheme and
 * UI language); Ratio's own section holds the owner's preferences (the memory items of that kind, to read) and the sign-in to
 * Ratio: the authenticator card with its recovery codes and the sign-in log of the Auth area. Where the owner signs in at the house, password and
 * authenticator are kept there: a text says so and only the log is left. A session opened with a recovery code gets the same page; the API refuses what it must not change.
 */
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { AppearanceCardComponent } from '@cogiart/common/appearance/card';
import { KcSignInLogCardComponent, KcTotpCardComponent, SessionStateService } from '@cogiart/common/auth';
import { KcBarRole } from '@cogiart/common/bar';
import { KcAppSectionsComponent, KcPageTitleComponent, KcSectionHeaderComponent } from '@cogiart/common/frame';
import { PROFILE_PREFERENCES_SECTION_ID, PROFILE_SECURITY_SECTION_ID } from '../../../domain/constants/settings-sections.constants';
import { scrollToSection } from '../../shared/fragment-scroll/scroll-to-section';
import { PreferencesCardComponent } from './preferences-card/preferences-card.component';

@Component({
  selector: 'ratio-profile-page',
  imports: [
    TranslateModule,
    KcPageTitleComponent,
    KcSectionHeaderComponent,
    KcAppSectionsComponent,
    AppearanceCardComponent,
    KcTotpCardComponent,
    KcSignInLogCardComponent,
    PreferencesCardComponent,
  ],
  templateUrl: './profile-page.component.html',
  styleUrl: '../settings/settings-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfilePageComponent {
  protected readonly role = KcBarRole.CONDUCT;
  private readonly session = inject(SessionStateService);
  protected readonly atHouse = computed(() => this.session.state()?.signInAtHouse === true);

  constructor() {
    scrollToSection([PROFILE_PREFERENCES_SECTION_ID, PROFILE_SECURITY_SECTION_ID]);
  }
}
