// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Profile page of Ratio in the outline all apps share: the section for all apps holds the library's appearance card (colour scheme and
 * UI language); Ratio has nothing of its own here, and inside the client shell the other apps stand as rows.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { AppearanceCardComponent } from '@cogiart/common/appearance/card';
import { KcBarRole } from '@cogiart/common/bar';
import { KcAppSectionsComponent, KcPageTitleComponent } from '@cogiart/common/frame';

@Component({
  selector: 'ratio-profile-page',
  imports: [TranslateModule, KcPageTitleComponent, KcAppSectionsComponent, AppearanceCardComponent],
  templateUrl: './profile-page.component.html',
  styleUrl: '../settings/settings-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfilePageComponent {
  protected readonly role = KcBarRole.CONDUCT;
}
