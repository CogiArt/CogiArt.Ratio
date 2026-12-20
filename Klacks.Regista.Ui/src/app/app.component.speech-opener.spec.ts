// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { PreferenceSyncService } from '@klacks/common/appearance';
import { SessionStateService } from '@klacks/common/auth';
import { KC_SPEECH_SETTINGS_OPENER } from '@klacks/common/core';
import { AppComponent } from './app.component';
import { registaTestProviders } from './testing/regista-test-providers.testing';

describe('AppComponent speech settings opener', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [AppComponent],
      providers: [
        ...registaTestProviders(),
        {
          provide: SessionStateService,
          useValue: { state: signal({ state: 'SignedIn' }), errorKey: signal(null), load: () => of(null), signOut: () => of(null) },
        },
        { provide: PreferenceSyncService, useValue: { load: vi.fn() } },
      ],
    });
  });

  it('shows the settings at the speech section when the speech hint asks for it', () => {
    const fixture = TestBed.createComponent(AppComponent);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('regista-settings-page')).toBeNull();

    TestBed.inject(KC_SPEECH_SETTINGS_OPENER)();
    fixture.detectChanges();

    expect(element.querySelector('regista-settings-page')).not.toBeNull();
    expect(element.querySelector('#regista-nav-settings')?.getAttribute('aria-current')).toBe('page');
    expect(element.querySelector('#regista-settings-speech-heading')).not.toBeNull();
  });
});