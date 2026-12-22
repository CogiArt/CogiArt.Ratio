// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether a page inside the client shell that shows the session state itself can do its work, else why not; always ready in a plain
 * browser, where the route guard decides. Shared by the bar and the chat panel.
 * @param session - The library's session state service
 * @param hosted - Whether the page runs inside the client shell
 */
import { computed, Signal } from '@angular/core';
import { SessionStateName, SessionStateService } from '@cogiart/common/auth';
import { BarAccessState } from '../../domain/constants/bar-page.constants';
import { BarAccess } from '../../domain/models/bar/bar-access.type';

const SIGNED_IN: SessionStateName = 'SignedIn';
const SETUP_REQUIRED: SessionStateName = 'SetupRequired';

export function pageAccess(session: SessionStateService, hosted: Signal<boolean>): Signal<BarAccess> {
  return computed<BarAccess>(() => {
    if (!hosted()) return BarAccessState.READY;
    const state = session.state()?.state;
    if (state === SIGNED_IN) return BarAccessState.READY;
    if (session.errorKey() !== null) return BarAccessState.UNREACHABLE;
    if (state === undefined) return BarAccessState.LOADING;
    return state === SETUP_REQUIRED ? BarAccessState.SETUP_REQUIRED : BarAccessState.SIGNED_OUT;
  });
}
