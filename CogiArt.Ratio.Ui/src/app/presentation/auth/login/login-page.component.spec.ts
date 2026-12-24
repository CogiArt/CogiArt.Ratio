// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { KcLinkedSignInService, KcSignInPhase, KcSignInPhaseName, SessionStateService } from '@cogiart/common/auth';
import { FakeSessionState, sessionState } from '../../../testing/fake-session-state.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { LoginPageComponent } from './login-page.component';

describe('LoginPageComponent', () => {
  const phase = signal<KcSignInPhaseName>(KcSignInPhase.NEEDS_PERSON);
  const open = vi.fn(() => Promise.resolve(false));
  let session: FakeSessionState;

  const create = (signInAtHouse: boolean, passesSignIn: boolean): HTMLElement => {
    session = new FakeSessionState('SignedOut');
    session.state.set({ ...sessionState('SignedOut'), signInAtHouse });
    const linked = {
      phase,
      open,
      takesPart: () => passesSignIn,
      connection: signal('Home'),
      sourceName: signal('Home'),
      tooMany: signal(false),
      loadSource: vi.fn(),
    };
    TestBed.configureTestingModule({
      imports: [LoginPageComponent],
      providers: [
        ...ratioTestProviders(),
        provideRouter([]),
        { provide: SessionStateService, useValue: session },
        { provide: KcLinkedSignInService, useValue: linked },
      ],
    });
    const fixture = TestBed.createComponent(LoginPageComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  beforeEach(() => {
    vi.clearAllMocks();
    phase.set(KcSignInPhase.NEEDS_PERSON);
  });

  it.each([true, false])('asks for the own password and no other app without the shared sign-in (shell passes it on: %s)', (passes) => {
    const element = create(false, passes);

    expect(element.querySelector('#kc-sign-in-password')).not.toBeNull();
    expect(element.querySelector('kc-linked-sign-in')).toBeNull();
    expect(open).not.toHaveBeenCalled();
  });

  it('leads to the house by a button in a plain browser and asks for no password', () => {
    const element = create(true, false);

    expect(element.querySelector('#kc-house-sign-in')).not.toBeNull();
    expect(element.querySelector('input')).toBeNull();
  });

  it('asks the house through a shell that passes the sign-in on, and reads the session when it succeeded', () => {
    const element = create(true, true);

    expect(open).toHaveBeenCalledOnce();
    expect(element.querySelector('#kc-linked-sign-in')).not.toBeNull();
    expect(element.querySelector('input')).toBeNull();

    const loads = session.loads;
    phase.set(KcSignInPhase.SIGNED_IN);
    TestBed.tick();

    expect(session.loads).toBe(loads + 1);
  });
});
