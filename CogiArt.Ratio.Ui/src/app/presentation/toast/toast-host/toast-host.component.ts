// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows the toasts of the ToastService at the bottom right of the window (across the bottom on a narrow screen). A confirmation is a polite status, an error an assertive alert, so a screen reader
 * announces both; each toast has a close button. The text is bound as text, never as markup. The app mounts this host once.
 * @param toasts - The toasts shown now
 */
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import {
  TOAST_CLOSE_KEY,
  TOAST_ERROR,
  TOAST_LIVE_ASSERTIVE,
  TOAST_LIVE_POLITE,
  TOAST_ROLE_ALERT,
  TOAST_ROLE_STATUS,
} from '../../../domain/constants/toast.constants';
import { Toast } from '../../../domain/models/toast/toast.interface';
import { ToastService } from '../toast.service';

@Component({
  selector: 'ratio-toast-host',
  imports: [TranslateModule],
  templateUrl: './toast-host.component.html',
  styleUrl: './toast-host.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ToastHostComponent {
  private readonly service = inject(ToastService);
  protected readonly toasts = this.service.toasts;
  protected readonly closeKey = TOAST_CLOSE_KEY;
  protected readonly errorKind = TOAST_ERROR;

  protected roleOf(toast: Toast): string {
    return toast.kind === TOAST_ERROR ? TOAST_ROLE_ALERT : TOAST_ROLE_STATUS;
  }

  protected liveOf(toast: Toast): string {
    return toast.kind === TOAST_ERROR ? TOAST_LIVE_ASSERTIVE : TOAST_LIVE_POLITE;
  }

  protected close(toast: Toast): void {
    this.service.remove(toast.id);
  }
}
