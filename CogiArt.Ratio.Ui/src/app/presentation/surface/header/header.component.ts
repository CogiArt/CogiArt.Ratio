// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Top bar with the name of the app (a link to the main page) and the sign-out of this browser. A sign-out leads to the sign-in page.
 * @param signingOut - True while the sign-out is on its way
 */
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faRightFromBracket } from '@fortawesome/free-solid-svg-icons';
import { NgbTooltip } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { SessionStateService } from '@cogiart/common/auth';
import { DEFAULT_SIGNED_IN_URL, LOGIN_URL } from '../../../domain/constants/app-paths.constants';

@Component({
  selector: 'ratio-header',
  imports: [TranslateModule, NgbTooltip, RouterLink, FaIconComponent],
  templateUrl: './header.component.html',
  styleUrl: './header.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HeaderComponent {
  private readonly session = inject(SessionStateService);
  private readonly router = inject(Router);

  protected readonly homeUrl = DEFAULT_SIGNED_IN_URL;
  protected readonly signOutIcon = faRightFromBracket;
  readonly signingOut = signal(false);

  protected signOut(): void {
    if (this.signingOut()) return;
    this.signingOut.set(true);
    this.session
      .signOut()
      .pipe(finalize(() => this.signingOut.set(false)))
      .subscribe(() => void this.router.navigateByUrl(LOGIN_URL));
  }
}
