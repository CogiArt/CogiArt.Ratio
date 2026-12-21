// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Lets a page of the shell open only with a session: a missing owner goes to the setup, everyone else to the sign-in page with the
 * requested URL. When the API does not answer, the page never opens; the sign-in page shows that and offers to try again.
 */
import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';
import { SessionStateService } from '@cogiart/common/auth';
import { LOGIN_URL, RETURN_URL_PARAMETER, SETUP_URL } from '../../domain/constants/app-paths.constants';
import { safeReturnUrl } from '../../domain/helpers/return-url.helper';
import { knownSessionState } from './known-session-state.helper';

export const signedInGuard: CanActivateFn = (_route, routerState) => {
  const router = inject(Router);
  return knownSessionState(inject(SessionStateService)).pipe(
    map((state) => {
      if (state === 'SignedIn') return true;
      if (state === 'SetupRequired') return router.parseUrl(SETUP_URL);
      return router.createUrlTree([LOGIN_URL], { queryParams: { [RETURN_URL_PARAMETER]: safeReturnUrl(routerState.url) } });
    }),
  );
};
