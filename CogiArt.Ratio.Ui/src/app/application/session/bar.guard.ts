// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard of the bar page: inside the client shell the bar always opens and shows the session state itself (the bar window must never
 * lead to the sign-in or setup page); in a plain browser it is the signed-in guard.
 */
import { inject } from '@angular/core';
import { CanActivateFn } from '@angular/router';
import { KcShellHostService } from '@cogiart/common/core';
import { signedInGuard } from './signed-in.guard';

export const barGuard: CanActivateFn = (route, state) => (inject(KcShellHostService).isHosted() ? true : signedInGuard(route, state));
