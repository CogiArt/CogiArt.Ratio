// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Composition root of Regista: HTTP client with the request guard header and the session interceptor (a 401 loads the session state
 * again), translations (library texts merged with Regista's own), the library configuration with the four UI languages, Regista's
 * notifier, the speech settings opener, and the start of theme and language. The first page waits until the language file is loaded.
 */
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, importProvidersFrom, inject, provideAppInitializer } from '@angular/core';
import { TranslateLoader, TranslateModule } from '@ngx-translate/core';
import { kcTranslateLoader, provideKlacksCommon, UI_LANGUAGES } from '@klacks/common/core';
import { LanguageService } from '@klacks/common/language';
import { ThemeService } from '@klacks/common/theme';
import { REGISTA_APP_NAME, REGISTA_FALLBACK_LANGUAGE, REGISTA_STORAGE_PREFIX } from './regista.constants';
import { RegistaNotifier } from './regista-notifier';
import { registaRequestInterceptor } from './regista-request.interceptor';
import { provideSpeechSettingsOpener } from './provide-speech-settings-opener';
import { registaSessionInterceptor } from './regista-session.interceptor';
import { RegistaTranslateLoader } from './regista-translate-loader';

export const appConfig: ApplicationConfig = {
  providers: [
    provideHttpClient(withInterceptors([registaRequestInterceptor, registaSessionInterceptor])),
    provideKlacksCommon({
      storagePrefix: REGISTA_STORAGE_PREFIX,
      appName: REGISTA_APP_NAME,
      supportedLanguages: UI_LANGUAGES,
      fallbackLanguage: REGISTA_FALLBACK_LANGUAGE,
      notifier: RegistaNotifier,
    }),
    provideSpeechSettingsOpener(),
    importProvidersFrom(
      TranslateModule.forRoot({
        loader: { provide: TranslateLoader, useFactory: () => kcTranslateLoader(new RegistaTranslateLoader()) },
      }),
    ),
    provideAppInitializer(() => {
      inject(ThemeService).start();
      return inject(LanguageService).start();
    }),
  ],
};
