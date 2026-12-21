// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Specs that render the app with its real routes: the providers (the library configuration of ratioTestProviders, the real routes with
 * the input binding of the app, a FakeSessionState and a stub that counts the preference loads) and a helper that mounts the root
 * component and navigates to a URL.
 */
import { EnvironmentProviders, Provider } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router, withComponentInputBinding } from '@angular/router';
import { PreferenceSyncService } from '@cogiart/common/appearance';
import { SessionStateService } from '@cogiart/common/auth';
import { AppComponent } from '../app.component';
import { routes } from '../app.routes';
import { FakeSessionState } from './fake-session-state.testing';
import { ratioTestProviders } from './ratio-test-providers.testing';

export interface RatioApp {
  readonly fixture: ComponentFixture<AppComponent>;
  readonly element: HTMLElement;
  readonly router: Router;
  readonly session: FakeSessionState;
  readonly loadPreferences: ReturnType<typeof vi.fn>;
  readonly go: (url: string) => Promise<void>;
}

export function ratioAppProviders(session: FakeSessionState, loadPreferences: ReturnType<typeof vi.fn>): (Provider | EnvironmentProviders)[] {
  return [
    ...ratioTestProviders(),
    provideRouter(routes, withComponentInputBinding()),
    { provide: SessionStateService, useValue: session },
    { provide: PreferenceSyncService, useValue: { load: loadPreferences } },
  ];
}

export async function mountRatioApp(session: FakeSessionState, url: string, extraProviders: Provider[] = []): Promise<RatioApp> {
  const loadPreferences = vi.fn();
  TestBed.configureTestingModule({ imports: [AppComponent], providers: [...ratioAppProviders(session, loadPreferences), ...extraProviders] });
  const fixture = TestBed.createComponent(AppComponent);
  const router = TestBed.inject(Router);
  const go = async (target: string): Promise<void> => {
    await router.navigateByUrl(target);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };
  fixture.detectChanges();
  await go(url);
  return { fixture, element: fixture.nativeElement as HTMLElement, router, session, loadPreferences, go };
}
