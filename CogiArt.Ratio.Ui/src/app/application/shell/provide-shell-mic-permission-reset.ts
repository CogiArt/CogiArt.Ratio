// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Provides the library's microphone permission reset (KC_MIC_PERMISSION_RESET): inside the client shell it asks the shell to reset
 * the permission; in a plain browser it provides null, because the library offers the reset for every other value.
 */
import { inject, Provider } from '@angular/core';
import { KC_MIC_PERMISSION_RESET, KcShellHostService } from '@cogiart/common/core';
import { ShellSignalService } from './shell-signal.service';

export function provideShellMicPermissionReset(): Provider {
  return {
    provide: KC_MIC_PERMISSION_RESET,
    useFactory: () => {
      const signals = inject(ShellSignalService);
      if (!inject(KcShellHostService).isHosted()) return null;
      return (): Promise<void> => {
        signals.resetMicPermission();
        return Promise.resolve();
      };
    },
  };
}
