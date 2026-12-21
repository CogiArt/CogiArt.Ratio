// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The sign-in page: the library's sign-in card while the owner is signed out. While the session state is not known (loading, or the API
 * did not answer) it shows the loading text or the error with a retry. A success changes the session state, and the session route
 * service leads on to the page the owner wanted.
 */
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { KcSignInCardComponent, SessionStateService } from '@cogiart/common/auth';

@Component({
  selector: 'ratio-login-page',
  imports: [TranslateModule, KcSignInCardComponent],
  templateUrl: './login-page.component.html',
  styleUrl: './login-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LoginPageComponent {
  protected readonly session = inject(SessionStateService);

  protected reload(): void {
    this.session.load().subscribe();
  }
}
