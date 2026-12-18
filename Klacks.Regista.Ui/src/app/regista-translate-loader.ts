// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Loads Regista's own language file (src/i18n/<lang>.json, a chunk per language); kcTranslateLoader merges it over the library
 * texts. German for a language without a file.
 * @param lang - The UI language whose file is wanted
 */
import { TranslateLoader } from '@ngx-translate/core';
import { from, Observable } from 'rxjs';
import { TranslationCatalogue, UiLanguage, UI_LANGUAGES } from '@klacks/common/core';
import { REGISTA_FALLBACK_LANGUAGE } from './regista.constants';

const REGISTA_TRANSLATIONS: Readonly<Record<UiLanguage, () => Promise<{ default: TranslationCatalogue }>>> = {
  de: () => import('../i18n/de.json'),
  en: () => import('../i18n/en.json'),
  fr: () => import('../i18n/fr.json'),
  it: () => import('../i18n/it.json'),
};

export class RegistaTranslateLoader implements TranslateLoader {
  getTranslation(lang: string): Observable<TranslationCatalogue> {
    const language = UI_LANGUAGES.find((code) => code === lang) ?? REGISTA_FALLBACK_LANGUAGE;
    return from(REGISTA_TRANSLATIONS[language]().then((module) => module.default));
  }
}
