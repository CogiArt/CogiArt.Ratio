// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The leave question of the pages with input that is saved by a command: the library's kcUnsavedInputGuard. Only a session known to
 * have ended (sign-out, expiry) leaves without a question: the page must not stay on screen with its values. An unknown state asks.
 */
import { inject } from '@angular/core';
import { CanDeactivateFn } from '@angular/router';
import { SessionStateName, SessionStateService } from '@cogiart/common/auth';
import { kcUnsavedInputGuard } from '@cogiart/common/frame';

const ENDED: readonly SessionStateName[] = ['SignedOut', 'SetupRequired'];

export const unsavedInputGuard: CanDeactivateFn<unknown> = (component, route, state, next) => {
  const session = inject(SessionStateService).state()?.state;
  return session !== undefined && ENDED.includes(session) ? true : kcUnsavedInputGuard(component, route, state, next);
};
