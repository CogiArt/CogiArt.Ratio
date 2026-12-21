// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Providers for specs that render Ratio's pages with the real library components: the library configuration as in app.config.ts,
 * an HTTP client whose calls a spec answers (or leaves open) through HttpTestingController, and translations without files (the keys
 * are shown).
 */
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { EnvironmentProviders, importProvidersFrom, Provider } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { provideCogiArtCommon, UI_LANGUAGES } from '@cogiart/common/core';
import { provideSpeechSettingsOpener } from '../application/speech/provide-speech-settings-opener';
import { RATIO_APP_NAME, RATIO_FALLBACK_LANGUAGE, RATIO_STORAGE_PREFIX } from '../domain/constants/common.constants';
import { RatioNotifier } from '../presentation/toast/ratio-notifier';

export function ratioTestProviders(): (Provider | EnvironmentProviders)[] {
  return [
    provideHttpClient(),
    provideHttpClientTesting(),
    provideCogiArtCommon({
      storagePrefix: RATIO_STORAGE_PREFIX,
      appName: RATIO_APP_NAME,
      supportedLanguages: UI_LANGUAGES,
      fallbackLanguage: RATIO_FALLBACK_LANGUAGE,
      notifier: RatioNotifier,
    }),
    provideSpeechSettingsOpener(),
    importProvidersFrom(TranslateModule.forRoot()),
  ];
}
