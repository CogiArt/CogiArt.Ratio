// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells the library's app switcher what Ratio holds beyond its pages: the composer stays mounted while the owner changes the page, so
 * the leave guard never asks about its text, its blocks or a running recording, but opening another app would lose them.
 */
import { inject, Provider } from '@angular/core';
import { KC_HELD_ON_APP_SWITCH } from '@cogiart/common/frame';
import { ReloadHeldWorkService } from './reload-held-work.service';

export function provideAppSwitchHold(): Provider {
  return {
    provide: KC_HELD_ON_APP_SWITCH,
    useFactory: () => {
      const work = inject(ReloadHeldWorkService);
      return () => work.holds();
    },
  };
}
