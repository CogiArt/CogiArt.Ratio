// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Regista's notifier for the library: it keeps the i18n key of the last error or success text, which the shell shows in a status line.
 * @param message - The key of the last text, or null while there was none
 * @param isError - True when the last text was an error
 */
import { Injectable, signal } from '@angular/core';
import { KcNotifier } from '@klacks/common/core';

@Injectable({ providedIn: 'root' })
export class RegistaNotifier implements KcNotifier {
  readonly message = signal<string | null>(null);
  readonly isError = signal(false);

  error(textKey: string): void {
    this.isError.set(true);
    this.message.set(textKey);
  }

  success(textKey: string): void {
    this.isError.set(false);
    this.message.set(textKey);
  }

  clear(): void {
    this.message.set(null);
  }
}
