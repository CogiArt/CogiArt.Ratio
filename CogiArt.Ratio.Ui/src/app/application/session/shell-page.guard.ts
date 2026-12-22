// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard of the pages of the client shell's own windows (bar and chat panel): inside the shell they always open and show the session
 * state themselves (their windows must never lead to the sign-in or setup page); in a plain browser it is the signed-in guard.
 */
import { inject } from '@angular/core';
import { CanActivateFn } from '@angular/router';
import { KcShellHostService } from '@cogiart/common/core';
import { signedInGuard } from './signed-in.guard';

export const shellPageGuard: CanActivateFn = (route, state) => (inject(KcShellHostService).isHosted() ? true : signedInGuard(route, state));
