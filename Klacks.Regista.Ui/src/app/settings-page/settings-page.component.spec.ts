// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { registaTestProviders } from '../testing/regista-test-providers.testing';
import { SettingsPageComponent } from './settings-page.component';

const LIBRARY_CARDS: readonly string[] = [
  'kc-appearance-card',
  'kc-llm-settings-section',
  'kc-mcp-client-connections-card',
  'kc-mcp-client-audit-card',
  'kc-totp-card',
  'kc-sign-in-log-card',
];

describe('SettingsPageComponent', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [SettingsPageComponent], providers: registaTestProviders() });
  });

  it('renders the six library cards in their sections', () => {
    const fixture = TestBed.createComponent(SettingsPageComponent);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    for (const card of LIBRARY_CARDS) {
      expect(element.querySelector(card), card).not.toBeNull();
    }
    expect(element.querySelectorAll('h2.regista-settings-section-heading').length).toBe(4);
  });
});
