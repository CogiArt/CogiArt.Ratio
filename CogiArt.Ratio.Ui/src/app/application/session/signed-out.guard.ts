// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows the sign-in page only to someone without a session: a signed-in owner goes to the main page, a missing owner to the setup. When
 * the API does not answer, the page opens and shows that.
 */
import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';
import { SessionStateService } from '@cogiart/common/auth';
import { DEFAULT_SIGNED_IN_URL, SETUP_URL } from '../../domain/constants/app-paths.constants';
import { knownSessionState } from './known-session-state.helper';

export const signedOutGuard: CanActivateFn = () => {
  const router = inject(Router);
  return knownSessionState(inject(SessionStateService)).pipe(
    map((state) => {
      if (state === 'SignedIn') return router.parseUrl(DEFAULT_SIGNED_IN_URL);
      if (state === 'SetupRequired') return router.parseUrl(SETUP_URL);
      return true;
    }),
  );
};
