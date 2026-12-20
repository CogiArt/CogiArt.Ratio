// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { KC_SPEECH_SETTINGS_OPENER } from '@klacks/common/core';
import { registaTestProviders } from './testing/regista-test-providers.testing';
import { SettingsRequestService } from './settings-request.service';

describe('speech settings opener', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: registaTestProviders() }));

  it('is provided to the library and asks for the speech section of the settings', () => {
    const opener = TestBed.inject(KC_SPEECH_SETTINGS_OPENER, null);
    const requests = TestBed.inject(SettingsRequestService);

    expect(opener).not.toBeNull();
    expect(requests.requested()).toBeNull();
    opener?.();

    expect(requests.requested()).toBe('speech');
  });

  it('is cleared once the shell took the request', () => {
    const requests = TestBed.inject(SettingsRequestService);
    requests.open('speech');

    requests.clear();

    expect(requests.requested()).toBeNull();
  });
});