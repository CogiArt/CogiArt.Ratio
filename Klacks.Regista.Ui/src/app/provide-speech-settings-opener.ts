// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Provides the library's speech settings opener (KC_SPEECH_SETTINGS_OPENER): the hint that the speech service does not answer offers a
 * button that asks the shell, through SettingsRequestService, to open the settings at the speech section.
 */
import { inject, Provider } from '@angular/core';
import { KC_SPEECH_SETTINGS_OPENER } from '@klacks/common/core';
import { SETTINGS_SECTION_SPEECH } from './regista.constants';
import { SettingsRequestService } from './settings-request.service';

export function provideSpeechSettingsOpener(): Provider {
  return {
    provide: KC_SPEECH_SETTINGS_OPENER,
    useFactory: () => {
      const requests = inject(SettingsRequestService);
      return () => requests.open(SETTINGS_SECTION_SPEECH);
    },
  };
}
