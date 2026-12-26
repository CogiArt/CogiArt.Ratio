// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Ratio's toasts on the shared ones of CogiArt.Common: a confirmation is a message, an error an alarm that stays until it is
 * closed. Inside a frame the frame draws them. A toast shows the text exactly as given (the caller translates it). The list is
 * emptied when the session ends, because a toast can carry personal text.
 * @param toasts - The toasts shown now, oldest first, where no frame draws them
 * @param showSuccess - Shows a confirmation with the given text
 * @param showError - Shows an error with the given text
 */
import { computed, effect, inject, Injectable, untracked } from '@angular/core';
import { SessionStateService } from '@cogiart/common/auth';
import { KcToastService } from '@cogiart/common/frame';
import { TOAST_SIGNED_OUT_STATE } from '../../domain/constants/toast.constants';
import { Toast } from '../../domain/models/toast/toast.interface';

@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly shared = inject(KcToastService);

  readonly toasts = computed<readonly Toast[]>(() => this.shared.toasts().map(({ id, kind, text }) => ({ id, kind, text })));

  constructor() {
    const session = inject(SessionStateService);
    effect(() => {
      if (session.state()?.state === TOAST_SIGNED_OUT_STATE) {
        untracked(() => this.shared.clear());
      }
    });
  }

  showSuccess(text: string): void {
    this.shared.message(text);
  }

  showError(text: string): void {
    this.shared.alarm(text);
  }
}
