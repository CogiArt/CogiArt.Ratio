// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, CanActivateFn, GuardResult, provideRouter, Router, RouterStateSnapshot, UrlTree } from '@angular/router';
import { firstValueFrom, isObservable } from 'rxjs';
import { SessionStateName, SessionStateService } from '@cogiart/common/auth';
import { FakeSessionState } from '../../testing/fake-session-state.testing';
import { setupRequiredGuard } from './setup-required.guard';
import { signedInGuard } from './signed-in.guard';
import { signedOutGuard } from './signed-out.guard';

describe('session guards', () => {
  const run = async (guard: CanActivateFn, state: SessionStateName | null, url = '/memory', known = true): Promise<string | boolean> => {
    TestBed.resetTestingModule();
    const session = new FakeSessionState(known ? state : null);
    if (!known) session.onLoad = state;
    TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: SessionStateService, useValue: session }] });
    const result = TestBed.runInInjectionContext(() => guard({} as ActivatedRouteSnapshot, { url } as RouterStateSnapshot));
    const resolved: GuardResult = isObservable(result) ? await firstValueFrom(result) : await result;
    if (resolved instanceof UrlTree) return TestBed.inject(Router).serializeUrl(resolved);
    return resolved === true;
  };

  afterEach(() => TestBed.resetTestingModule());

  describe('signedInGuard', () => {
    it('opens the page with a session', async () => {
      expect(await run(signedInGuard, 'SignedIn')).toBe(true);
    });

    it('sends a missing owner to the setup', async () => {
      expect(await run(signedInGuard, 'SetupRequired')).toBe('/setup');
    });

    it('sends a signed-out owner to the sign-in page with the requested page', async () => {
      expect(await run(signedInGuard, 'SignedOut')).toBe('/login?returnUrl=%2Fmemory');
    });

    it('never opens the page when the API did not answer, but the sign-in page that shows it', async () => {
      expect(await run(signedInGuard, null, '/memory', false)).toBe('/login?returnUrl=%2Fmemory');
    });

    it('asks the API when the state is not known yet', async () => {
      expect(await run(signedInGuard, 'SignedIn', '/memory', false)).toBe(true);
    });

    it('does not carry a sign-in page or a foreign target as return URL', async () => {
      expect(await run(signedInGuard, 'SignedOut', '/login')).toBe('/login?returnUrl=%2Foverview');
      expect(await run(signedInGuard, 'SignedOut', '//evil.example')).toBe('/login?returnUrl=%2Foverview');
    });
  });

  describe('signedOutGuard', () => {
    it('opens the sign-in page without a session', async () => {
      expect(await run(signedOutGuard, 'SignedOut')).toBe(true);
    });

    it('opens the sign-in page when the API did not answer (it shows that)', async () => {
      expect(await run(signedOutGuard, null, '/login', false)).toBe(true);
    });

    it('sends a signed-in owner to the main page and a missing owner to the setup', async () => {
      expect(await run(signedOutGuard, 'SignedIn')).toBe('/overview');
      expect(await run(signedOutGuard, 'SetupRequired')).toBe('/setup');
    });
  });

  describe('setupRequiredGuard', () => {
    it('opens the first-start page while no owner exists', async () => {
      expect(await run(setupRequiredGuard, 'SetupRequired')).toBe(true);
    });

    it('sends everyone else away', async () => {
      expect(await run(setupRequiredGuard, 'SignedIn')).toBe('/overview');
      expect(await run(setupRequiredGuard, 'SignedOut')).toBe('/login');
      expect(await run(setupRequiredGuard, null, '/setup', false)).toBe('/login');
    });
  });
});
