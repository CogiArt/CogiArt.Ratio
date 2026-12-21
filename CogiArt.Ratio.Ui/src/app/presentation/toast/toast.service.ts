// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The list of toasts Ratio shows: every confirmation and error of the app ends here. A toast shows the text exactly as given (the caller translates it),
 * leaves after its own time, and at most a fixed number show at once, the oldest leaving first. The stack empties when the session ends, because a toast can carry personal text.
 * @param toasts - The toasts shown now, oldest first
 * @param showSuccess - Shows a short-lived confirmation with the given text
 * @param showError - Shows a longer-lived error with the given text
 * @param remove - Removes the toast with the given id
 */
import { effect, inject, Injectable, signal, untracked } from '@angular/core';
import { SessionStateService } from '@cogiart/common/auth';
import {
  TOAST_ERROR,
  TOAST_ERROR_DISMISS_MS,
  TOAST_SIGNED_OUT_STATE,
  TOAST_STACK_LIMIT,
  TOAST_SUCCESS,
  TOAST_SUCCESS_DISMISS_MS,
} from '../../domain/constants/toast.constants';
import { ToastKind } from '../../domain/models/toast/toast-kind.type';
import { Toast } from '../../domain/models/toast/toast.interface';

@Injectable({ providedIn: 'root' })
export class ToastService {
  readonly toasts = signal<Toast[]>([]);
  private readonly timers = new Map<string, ReturnType<typeof setTimeout>>();
  private counter = 0;

  constructor() {
    const session = inject(SessionStateService);
    effect(() => {
      if (session.state()?.state === TOAST_SIGNED_OUT_STATE) {
        untracked(() => this.clear());
      }
    });
  }

  showSuccess(text: string): void {
    this.add(text, TOAST_SUCCESS, TOAST_SUCCESS_DISMISS_MS);
  }

  showError(text: string): void {
    this.add(text, TOAST_ERROR, TOAST_ERROR_DISMISS_MS);
  }

  remove(id: string): void {
    this.stopTimer(id);
    this.toasts.update((toasts) => toasts.filter((toast) => toast.id !== id));
  }

  private clear(): void {
    this.timers.forEach((timer) => clearTimeout(timer));
    this.timers.clear();
    this.toasts.set([]);
  }

  private add(text: string, kind: ToastKind, dismissMs: number): void {
    if (text === '' || this.toasts().some((toast) => toast.text === text)) {
      return;
    }

    const id = `toast-${++this.counter}`;
    const kept = this.toasts().slice(-(TOAST_STACK_LIMIT - 1));
    this.toasts().filter((toast) => !kept.includes(toast)).forEach((toast) => this.stopTimer(toast.id));
    this.toasts.set([...kept, { id, text, kind }]);
    this.timers.set(id, setTimeout(() => this.remove(id), dismissMs));
  }

  private stopTimer(id: string): void {
    clearTimeout(this.timers.get(id));
    this.timers.delete(id);
  }
}
