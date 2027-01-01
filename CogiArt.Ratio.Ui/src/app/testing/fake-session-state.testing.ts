// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A stand-in for the library's SessionStateService in specs: the state is a signal a spec sets, load() reports the state a spec has
 * scheduled (or keeps the current one), markSignedOut() and signOut() end the session, endedElsewhere() loads and
 * takes a state it cannot read as the end.
 * @param state - The current session state, or null while unknown
 * @param errorKey - The error key of a failed load, or null
 * @param onLoad - The state the next load() reports; undefined keeps the current state (null models an API that does not answer)
 * @param loads - How many times load() was called
 */
import { signal } from '@angular/core';
import { Observable, of } from 'rxjs';
import { SessionState, SessionStateName } from '@cogiart/common/auth';

export const sessionState = (name: SessionStateName): SessionState => ({
  state: name,
  passwordMinLength: 8,
  passwordMaxLength: 128,
  setupCodeRequired: false,
  secondFactorRequired: false,
  passkeysEnabled: false,
  serverMode: false,
});

export class FakeSessionState {
  readonly state = signal<SessionState | null>(null);
  readonly errorKey = signal<string | null>(null);
  onLoad: SessionStateName | null | undefined;
  loads = 0;

  constructor(initial: SessionStateName | null = null) {
    this.state.set(initial === null ? null : sessionState(initial));
  }

  load(): Observable<SessionState | null> {
    this.loads++;
    if (this.onLoad !== undefined) {
      this.state.set(this.onLoad === null ? null : sessionState(this.onLoad));
    }
    return of(this.state());
  }

  signOut(): Observable<SessionState | null> {
    this.state.set(sessionState('SignedOut'));
    return of(this.state());
  }

  endedElsewhere(): Observable<SessionState | null> {
    const known = this.state();
    this.load();
    if (this.state() === null && known !== null) this.set('SignedOut');
    return of(this.state());
  }

  markSignedOut(): void {
    if (this.state() !== null) this.set('SignedOut');
  }

  set(name: SessionStateName): void {
    this.state.set(sessionState(name));
  }
}
