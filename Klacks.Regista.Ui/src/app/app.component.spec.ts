// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { PreferenceSyncService } from '@klacks/common/appearance';
import { SessionStateService } from '@klacks/common/auth';
import { AppComponent } from './app.component';
import { registaTestProviders } from './testing/regista-test-providers.testing';

interface FakeState {
  state: string;
}

describe('AppComponent', () => {
  let state: ReturnType<typeof signal<FakeState | null>>;
  let loadPreferences: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    state = signal<FakeState | null>(null);
    loadPreferences = vi.fn();
    TestBed.configureTestingModule({
      imports: [AppComponent],
      providers: [
        ...registaTestProviders(),
        {
          provide: SessionStateService,
          useValue: { state, errorKey: signal(null), load: () => of(null), signOut: () => of(null) },
        },
        { provide: PreferenceSyncService, useValue: { load: loadPreferences } },
      ],
    });
  });

  const render = (value: FakeState | null): HTMLElement => {
    state.set(value);
    const fixture = TestBed.createComponent(AppComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  it('shows the setup card when no owner exists', () => {
    const element = render({ state: 'SetupRequired' });
    expect(element.querySelector('kc-setup-card')).not.toBeNull();
    expect(element.querySelector('regista-main-page')).toBeNull();
  });

  it('shows the sign-in card when signed out', () => {
    const element = render({ state: 'SignedOut' });
    expect(element.querySelector('kc-sign-in-card')).not.toBeNull();
    expect(element.querySelector('regista-main-page')).toBeNull();
  });

  it('shows the main page when signed in and switches to the settings', () => {
    const fixture = TestBed.createComponent(AppComponent);
    state.set({ state: 'SignedIn' });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('regista-main-page')).not.toBeNull();

    (element.querySelector('#regista-nav-settings') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(element.querySelector('regista-settings-page')).not.toBeNull();
    expect(element.querySelector('regista-main-page')).toBeNull();
  });

  it('opens the settings when a notice on the main page asks for them', () => {
    const fixture = TestBed.createComponent(AppComponent);
    state.set({ state: 'SignedIn' });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    const main = fixture.debugElement.query((node) => node.name === 'regista-main-page');
    main.triggerEventHandler('openSettings', 'ai');
    fixture.detectChanges();

    expect(element.querySelector('regista-settings-page')).not.toBeNull();
    expect(element.querySelector('#regista-nav-settings')?.getAttribute('aria-current')).toBe('page');
  });

  it('switches to the memory page, which loads the memory', () => {
    const fixture = TestBed.createComponent(AppComponent);
    state.set({ state: 'SignedIn' });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    (element.querySelector('#regista-nav-memory') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(element.querySelector('regista-memory-page')).not.toBeNull();
    expect(element.querySelector('#regista-nav-memory')?.getAttribute('aria-current')).toBe('page');
    TestBed.inject(HttpTestingController).expectOne('/api/memory').flush({ items: [], candidates: [], counts: { proposed: 0, kept: 0, rejected: 0, expired: 0 } });
  });

  it('loads the server preferences once the owner is signed in', () => {
    const fixture = TestBed.createComponent(AppComponent);
    fixture.detectChanges();
    expect(loadPreferences).not.toHaveBeenCalled();

    state.set({ state: 'SignedIn' });
    TestBed.tick();
    expect(loadPreferences).toHaveBeenCalledTimes(1);
  });
});
