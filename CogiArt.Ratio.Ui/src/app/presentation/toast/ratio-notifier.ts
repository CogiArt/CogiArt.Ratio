// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Ratio's notifier for the library: an error or success key becomes a toast in the current language. The library hands its texts as i18n keys, so the key is translated here.
 * @param toast - Ratio's toast list
 * @param translate - Translates the key into the current UI language
 */
import { inject, Injectable } from '@angular/core';
import { KcNotifier } from '@cogiart/common/core';
import { TranslateService } from '@ngx-translate/core';
import { ToastService } from './toast.service';

@Injectable({ providedIn: 'root' })
export class RatioNotifier implements KcNotifier {
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);

  error(textKey: string): void {
    this.toast.showError(this.translate.instant(textKey));
  }

  success(textKey: string): void {
    this.toast.showSuccess(this.translate.instant(textKey));
  }
}
