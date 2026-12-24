// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Composition root of Ratio: router (the query parameter of the settings route becomes the input of the page; a part of the app that cannot be loaded after an update loads the page in full, see ratioReloadOnChunkError), HTTP client with the request guard header and the session interceptor (a 401 loads the session state
 * again), translations (library texts merged with Ratio's own), the library configuration with the four UI languages, Ratio's
 * notifier, the speech settings opener, the microphone permission reset of the client shell, the answer about Ratio's own unsaved input (section outline and leave guard), and the start of theme and language. The first page waits until the language file is loaded.
 */
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, importProvidersFrom, inject, provideAppInitializer } from '@angular/core';
import { provideRouter, withComponentInputBinding, withNavigationErrorHandler } from '@angular/router';
import { TranslateLoader, TranslateModule } from '@ngx-translate/core';
import { kcTranslateLoader, provideCogiArtCommon, UI_LANGUAGES } from '@cogiart/common/core';
import { LanguageService } from '@cogiart/common/language';
import { ThemeService } from '@cogiart/common/theme';
import { RATIO_APP_NAME, RATIO_FALLBACK_LANGUAGE, RATIO_STORAGE_PREFIX } from './domain/constants/common.constants';
import { routes } from './app.routes';
import { RatioNotifier } from './presentation/toast/ratio-notifier';
import { ratioRequestInterceptor } from './infrastructure/http/ratio-request.interceptor';
import { provideSectionOutline } from './application/shell/provide-section-outline';
import { provideShellMicPermissionReset } from './application/shell/provide-shell-mic-permission-reset';
import { ratioReloadOnChunkError } from './application/shell/reload-on-chunk-error.helper';
import { provideSpeechSettingsOpener } from './application/speech/provide-speech-settings-opener';
import { sessionExpiredInterceptor } from './application/session/session-expired.interceptor';
import { RatioTranslateLoader } from './infrastructure/i18n/ratio-translate-loader';

export const appConfig: ApplicationConfig = {
  providers: [
    provideRouter(routes, withComponentInputBinding(), withNavigationErrorHandler(ratioReloadOnChunkError)),
    provideHttpClient(withInterceptors([ratioRequestInterceptor, sessionExpiredInterceptor])),
    provideCogiArtCommon({
      storagePrefix: RATIO_STORAGE_PREFIX,
      appName: RATIO_APP_NAME,
      supportedLanguages: UI_LANGUAGES,
      fallbackLanguage: RATIO_FALLBACK_LANGUAGE,
      notifier: RatioNotifier,
    }),
    provideSpeechSettingsOpener(),
    provideShellMicPermissionReset(),
    provideSectionOutline(),
    importProvidersFrom(
      TranslateModule.forRoot({
        loader: { provide: TranslateLoader, useFactory: () => kcTranslateLoader(new RatioTranslateLoader()) },
      }),
    ),
    provideAppInitializer(() => {
      inject(ThemeService).start();
      return inject(LanguageService).start();
    }),
  ],
};
