// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The sign-in page: the library's sign-in card while the owner is signed out. While the session state is not known (loading, or the API
 * did not answer) it shows the loading text or the error with a retry. A success changes the session state, and the session route
 * service leads on to the page the owner wanted. Where the owner signs in at the house the card shows the button that leads there; inside
 * a client shell that passes the sign-in on the house is asked through the shell first (kc-linked-sign-in). An install with a password of
 * its own sees only the card, in the shell too.
 */
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { KcLinkedSignInComponent, KcLinkedSignInService, KcSignInCardComponent, SessionStateService } from '@cogiart/common/auth';

@Component({
  selector: 'ratio-login-page',
  imports: [TranslateModule, KcLinkedSignInComponent, KcSignInCardComponent],
  templateUrl: './login-page.component.html',
  styleUrl: './login-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LoginPageComponent {
  protected readonly session = inject(SessionStateService);
  private readonly linked = inject(KcLinkedSignInService);
  protected readonly sharedSignIn = computed(() => this.session.state()?.signInAtHouse === true && this.linked.takesPart());

  protected reload(): void {
    this.session.load().subscribe();
  }
}
