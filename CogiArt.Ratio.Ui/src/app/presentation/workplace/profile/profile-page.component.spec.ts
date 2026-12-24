// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SessionStateService } from '@cogiart/common/auth';
import { FakeSessionState, sessionState } from '../../../testing/fake-session-state.testing';
import { mountRatioApp } from '../../../testing/ratio-app.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { ProfilePageComponent } from './profile-page.component';

describe('ProfilePageComponent', () => {
  it('shows theme and language in the section for all apps and the own section after it', () => {
    TestBed.configureTestingModule({ imports: [ProfilePageComponent], providers: [...ratioTestProviders(), provideRouter([])] });
    const fixture = TestBed.createComponent(ProfilePageComponent);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('#kc-section-all kc-appearance-card')).not.toBeNull();
    expect(element.querySelector('#kc-section-conduct kc-section-header h2')).not.toBeNull();
  });

  it('holds the sign-in to Ratio in the own section: authenticator app and sign-in log', () => {
    TestBed.configureTestingModule({ imports: [ProfilePageComponent], providers: [...ratioTestProviders(), provideRouter([])] });
    const fixture = TestBed.createComponent(ProfilePageComponent);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('#kc-section-conduct kc-totp-card')).not.toBeNull();
    expect(element.querySelector('#kc-section-conduct kc-sign-in-log-card')).not.toBeNull();
  });

  it('keeps only the log and says why where the owner signs in with the shared sign-in', () => {
    const session = new FakeSessionState('SignedIn');
    session.state.set({ ...sessionState('SignedIn'), signInAtHouse: true });
    TestBed.configureTestingModule({
      imports: [ProfilePageComponent],
      providers: [...ratioTestProviders(), provideRouter([]), { provide: SessionStateService, useValue: session }],
    });
    const fixture = TestBed.createComponent(ProfilePageComponent);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('#ratio-profile-security-house')).not.toBeNull();
    expect(element.querySelector('kc-totp-card')).toBeNull();
    expect(element.querySelector('kc-sign-in-log-card')).not.toBeNull();
  });

  it('stays on the page when the API refuses a change to a session opened with a recovery code', async () => {
    const app = await mountRatioApp(new FakeSessionState('SignedIn'), '/profile');
    const http = TestBed.inject(HttpTestingController);
    const settle = async (): Promise<void> => {
      await app.fixture.whenStable();
      app.fixture.detectChanges();
    };
    http.expectOne('/api/session/second-factor').flush({
      totpEnabled: true,
      totpEnrolledUtc: '2026-12-01T10:00:00Z',
      recoveryCodesLeft: 9,
      canDisable: true,
      replaceNeedsCurrentCode: false,
    });
    await settle();

    (app.element.querySelector('#kc-totp-renew') as HTMLButtonElement).click();
    http
      .expectOne('/api/session/recovery-codes')
      .flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Restricted': 'recovery' } });
    await settle();

    expect(app.router.url).toBe('/profile');
    expect(app.element.querySelector('#kc-totp-error .error-text')).not.toBeNull();
    expect(app.element.querySelector('kc-step-up-form')).toBeNull();
  });
});
