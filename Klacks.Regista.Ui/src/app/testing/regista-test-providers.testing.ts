// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Providers for specs that render Regista's pages with the real library components: the library configuration as in app.config.ts,
 * an HTTP client whose calls a spec answers (or leaves open) through HttpTestingController, and translations without files (the keys
 * are shown).
 */
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { EnvironmentProviders, importProvidersFrom, Provider } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { provideKlacksCommon, UI_LANGUAGES } from '@klacks/common/core';
import { provideSpeechSettingsOpener } from '../provide-speech-settings-opener';
import { REGISTA_APP_NAME, REGISTA_FALLBACK_LANGUAGE, REGISTA_STORAGE_PREFIX } from '../regista.constants';
import { RegistaNotifier } from '../regista-notifier';

export function registaTestProviders(): (Provider | EnvironmentProviders)[] {
  return [
    provideHttpClient(),
    provideHttpClientTesting(),
    provideKlacksCommon({
      storagePrefix: REGISTA_STORAGE_PREFIX,
      appName: REGISTA_APP_NAME,
      supportedLanguages: UI_LANGUAGES,
      fallbackLanguage: REGISTA_FALLBACK_LANGUAGE,
      notifier: RegistaNotifier,
    }),
    provideSpeechSettingsOpener(),
    importProvidersFrom(TranslateModule.forRoot()),
  ];
}
