// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The speech settings opener of the bar page (KC_SPEECH_SETTINGS_OPENER, overriding the app's one): the bar window has no settings
 * page of its own, so inside the client shell the hint of the unreachable speech service asks the shell to open the settings; in a
 * plain browser it asks for the speech section like everywhere else.
 */
import { inject, Provider } from '@angular/core';
import { KC_SPEECH_SETTINGS_OPENER, KcShellHostService } from '@cogiart/common/core';
import { SETTINGS_SECTION_SPEECH } from '../../domain/constants/settings-sections.constants';
import { ShellSignalService } from '../shell/shell-signal.service';
import { SettingsRequestService } from './settings-request.service';

export function provideBarSpeechSettingsOpener(): Provider {
  return {
    provide: KC_SPEECH_SETTINGS_OPENER,
    useFactory: () => {
      const host = inject(KcShellHostService);
      const signals = inject(ShellSignalService);
      const requests = inject(SettingsRequestService);
      return () => (host.isHosted() ? signals.openSettings() : requests.open(SETTINGS_SECTION_SPEECH));
    },
  };
}
