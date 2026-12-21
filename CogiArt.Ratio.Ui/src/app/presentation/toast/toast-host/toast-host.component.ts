// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows the toasts of the ToastService as ngb-toast below the header at the right edge of the window (across the width on a narrow screen), like the Dictor toast host: each toast hides itself after the time of its kind
 * (autohide and delay) and has a close button of its own. A confirmation is a polite status, an error an assertive alert, so a screen reader announces both. The text is bound as text, never as markup. The app mounts this host once.
 * @param toasts - The toasts shown now
 */
import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { NgbToast } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import {
  TOAST_CLOSE_KEY,
  TOAST_ERROR,
  TOAST_ERROR_DISMISS_MS,
  TOAST_SUCCESS_DISMISS_MS,
} from '../../../domain/constants/toast.constants';
import { Toast } from '../../../domain/models/toast/toast.interface';
import { ToastService } from '../toast.service';

@Component({
  selector: 'ratio-toast-host',
  imports: [NgbToast, NgTemplateOutlet, TranslateModule],
  templateUrl: './toast-host.component.html',
  styleUrl: './toast-host.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ToastHostComponent {
  private readonly service = inject(ToastService);
  protected readonly toasts = this.service.toasts;
  protected readonly closeKey = TOAST_CLOSE_KEY;
  protected readonly errorKind = TOAST_ERROR;
  protected readonly successDelayMs = TOAST_SUCCESS_DISMISS_MS;
  protected readonly errorDelayMs = TOAST_ERROR_DISMISS_MS;

  protected close(toast: Toast): void {
    this.service.remove(toast.id);
  }
}
