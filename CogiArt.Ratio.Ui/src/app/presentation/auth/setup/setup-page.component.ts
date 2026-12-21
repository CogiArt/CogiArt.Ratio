// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The first-start page: the library's setup card while no owner exists. A success changes the session state, and the session route
 * service leads on to the main page.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { KcSetupCardComponent } from '@cogiart/common/auth';

@Component({
  selector: 'ratio-setup-page',
  imports: [TranslateModule, KcSetupCardComponent],
  templateUrl: './setup-page.component.html',
  styleUrl: './setup-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SetupPageComponent {}
