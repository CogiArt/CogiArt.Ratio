// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { KC_MIC_PERMISSION_RESET } from '@cogiart/common/core';
import { fakeShellSignals, hostedShellHost, shellSignalsProvider } from '../../testing/shell-host.testing';
import { ratioTestProviders } from '../../testing/ratio-test-providers.testing';

describe('microphone permission reset for the library', () => {
  it('is not offered in a plain browser', () => {
    TestBed.configureTestingModule({ providers: ratioTestProviders() });

    expect(TestBed.inject(KC_MIC_PERMISSION_RESET, null, { optional: true })).toBeNull();
  });

  it('asks the shell to reset the permission when hosted', async () => {
    const signals = fakeShellSignals();
    TestBed.configureTestingModule({ providers: [...ratioTestProviders(), hostedShellHost(), shellSignalsProvider(signals)] });

    await TestBed.inject(KC_MIC_PERMISSION_RESET)();

    expect(signals.resetMicPermission).toHaveBeenCalledTimes(1);
  });
});
