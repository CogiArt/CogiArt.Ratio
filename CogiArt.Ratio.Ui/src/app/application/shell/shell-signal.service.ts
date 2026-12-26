// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The signals of Ratio's pages to the client shell: a real navigation of the page to a reserved path (a router navigation would
 * stay inside the page and never reach the shell). Every signal does nothing unless KcShellHostService reports the page as hosted.
 * sent carries the id of the accepted run.
 */
import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';
import { KcShellHostService, kcShellShowsOneBar } from '@cogiart/common/core';
import {
  BAR_CLOSE_URL,
  BAR_CONTRACT_PARAMETER,
  BAR_DRAG_URL,
  BAR_ESCAPE_URL,
  BAR_LOGIN_URL,
  BAR_ORDER_PARAMETER,
  BAR_READY_URL,
  BAR_SENT_URL,
  BAR_SETTINGS_URL,
  BAR_SIGNAL_CONTRACT,
  BAR_TOGGLE_ANSWER_URL,
  PANEL_CLOSE_URL,
  SHELL_MIC_PRIVACY_URL,
  SHELL_MIC_RESET_URL,
} from '../../domain/constants/shell-signal.constants';

@Injectable({ providedIn: 'root' })
export class ShellSignalService {
  private readonly document = inject(DOCUMENT);
  private readonly host = inject(KcShellHostService);

  ready(): void {
    this.navigate(this.withParameter(BAR_READY_URL, BAR_CONTRACT_PARAMETER, String(BAR_SIGNAL_CONTRACT)));
  }

  close(): void {
    this.navigate(BAR_CLOSE_URL);
  }

  escape(): void {
    this.navigate(BAR_ESCAPE_URL);
  }

  sent(runId: string): void {
    // The one bar of a frame only asks for the chat window: it names nothing.
    this.navigate(kcShellShowsOneBar(this.document.defaultView) ? BAR_SENT_URL : this.withParameter(BAR_SENT_URL, BAR_ORDER_PARAMETER, runId));
  }

  login(): void {
    this.navigate(BAR_LOGIN_URL);
  }

  toggleAnswer(): void {
    this.navigate(BAR_TOGGLE_ANSWER_URL);
  }

  openSettings(): void {
    this.navigate(BAR_SETTINGS_URL);
  }

  drag(): void {
    this.navigate(BAR_DRAG_URL);
  }

  closePanel(): void {
    this.navigate(PANEL_CLOSE_URL);
  }

  resetMicPermission(): void {
    this.navigate(SHELL_MIC_RESET_URL);
  }

  openMicPrivacy(): void {
    this.navigate(SHELL_MIC_PRIVACY_URL);
  }

  private withParameter(url: string, name: string, value: string): string {
    return `${url}?${new URLSearchParams({ [name]: value }).toString()}`;
  }

  private navigate(url: string): void {
    if (this.host.isHosted()) this.document.defaultView?.location.assign(url);
  }
}
