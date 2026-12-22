// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Providers for specs that render Ratio's pages with the real library components: the library configuration as in app.config.ts,
 * an HTTP client whose calls a spec answers (or leaves open) through HttpTestingController, and translations without files (the keys
 * are shown). The ng-bootstrap animations are off: the test DOM has no transition styles, so the library would start its transition timer
 * with a NaN duration (TimeoutNaNWarning).
 */
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { EnvironmentProviders, importProvidersFrom, Provider } from '@angular/core';
import { NgbConfig } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { provideCogiArtCommon, UI_LANGUAGES } from '@cogiart/common/core';
import { provideShellMicPermissionReset } from '../application/shell/provide-shell-mic-permission-reset';
import { provideSpeechSettingsOpener } from '../application/speech/provide-speech-settings-opener';
import { RATIO_APP_NAME, RATIO_FALLBACK_LANGUAGE, RATIO_STORAGE_PREFIX } from '../domain/constants/common.constants';
import { RatioNotifier } from '../presentation/toast/ratio-notifier';

const withoutNgbAnimation = (): NgbConfig => Object.assign(new NgbConfig(), { animation: false });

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
    { provide: NgbConfig, useFactory: withoutNgbAnimation },
    provideSpeechSettingsOpener(),
    provideShellMicPermissionReset(),
    importProvidersFrom(TranslateModule.forRoot()),
  ];
}
