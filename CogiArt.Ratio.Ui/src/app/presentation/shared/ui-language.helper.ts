// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The language the page is shown in, as a signal, so a date is written again when the owner changes it. Call it in an injection context.
 */
import { computed, inject, Signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { TranslateService } from '@ngx-translate/core';

export function uiLanguage(): Signal<string> {
  const translator = inject(TranslateService);
  const change = toSignal(translator.onLangChange);
  return computed(() => change()?.lang || translator.currentLang || navigator.language);
}