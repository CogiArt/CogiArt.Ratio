// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Loads Ratio's own language file (src/i18n/<lang>.json, a chunk per language); kcTranslateLoader merges it over the library
 * texts. German for a language without a file.
 * @param lang - The UI language whose file is wanted
 */
import { TranslateLoader } from '@ngx-translate/core';
import { from, Observable } from 'rxjs';
import { TranslationCatalogue, UiLanguage, UI_LANGUAGES } from '@cogiart/common/core';
import { RATIO_FALLBACK_LANGUAGE } from '../../domain/constants/common.constants';

const RATIO_TRANSLATIONS: Readonly<Record<UiLanguage, () => Promise<{ default: TranslationCatalogue }>>> = {
  de: () => import('../../../i18n/de.json'),
  en: () => import('../../../i18n/en.json'),
  fr: () => import('../../../i18n/fr.json'),
  it: () => import('../../../i18n/it.json'),
};

export class RatioTranslateLoader implements TranslateLoader {
  getTranslation(lang: string): Observable<TranslationCatalogue> {
    const language = UI_LANGUAGES.find((code) => code === lang) ?? RATIO_FALLBACK_LANGUAGE;
    return from(RATIO_TRANSLATIONS[language]().then((module) => module.default));
  }
}
