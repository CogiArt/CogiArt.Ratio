// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The leave question of the pages with input that is saved by a command: the library's kcUnsavedInputGuard while the owner is signed
 * in. Once the session has ended (sign-out, expiry) the page is left without a question: it must not stay on screen with its values.
 */
import { inject } from '@angular/core';
import { CanDeactivateFn } from '@angular/router';
import { SessionStateName, SessionStateService } from '@cogiart/common/auth';
import { kcUnsavedInputGuard } from '@cogiart/common/frame';

const SIGNED_IN: SessionStateName = 'SignedIn';

export const unsavedInputGuard: CanDeactivateFn<unknown> = (component, route, state, next) =>
  inject(SessionStateService).state()?.state === SIGNED_IN ? kcUnsavedInputGuard(component, route, state, next) : true;
