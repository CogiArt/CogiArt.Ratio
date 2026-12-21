// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The session state a route guard decides on: the state the app already knows, else the one the API reports now (null when the API did
 * not answer). A signed-in state that ended meanwhile is corrected by the session expiry route service when a call answers 401.
 * @param session - The library's session state service
 */
import { map, Observable, of } from 'rxjs';
import { SessionStateName, SessionStateService } from '@cogiart/common/auth';

export function knownSessionState(session: SessionStateService): Observable<SessionStateName | null> {
  const known = session.state();
  if (known !== null) return of(known.state);
  return session.load().pipe(map((state) => state?.state ?? null));
}
