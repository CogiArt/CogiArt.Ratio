// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Root of Ratio: hosts the router outlet and the toast host (mounted once, for every page and every session state), starts the session
 * route service that leads the owner to the sign-in, the setup or the wanted page when the session state changes, and loads the server
 * preferences each time the owner is signed in.
 */
import { ChangeDetectionStrategy, Component, computed, effect, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { PreferenceSyncService } from '@cogiart/common/appearance';
import { SessionStateService } from '@cogiart/common/auth';
import { SessionRouteService } from './application/session/session-route.service';
import { ToastHostComponent } from './presentation/toast/toast-host/toast-host.component';

@Component({
  selector: 'ratio-root',
  imports: [RouterOutlet, ToastHostComponent],
  template: '<router-outlet /><ratio-toast-host />',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AppComponent {
  private readonly session = inject(SessionStateService);
  private readonly preferences = inject(PreferenceSyncService);
  private readonly signedIn = computed(() => this.session.state()?.state === 'SignedIn');

  constructor() {
    inject(SessionRouteService);
    effect(() => {
      if (this.signedIn()) this.preferences.load();
    });
  }
}
