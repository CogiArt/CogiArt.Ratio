// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The owner asked for help with a line: the text that would go out is built once here and shown as a preview in the conversation, which
 * sends exactly this text when the owner says so. Asking writes and sends nothing. The preview stays over page changes until the owner
 * cancels it, its run is accepted, another line is chosen or the session ends.
 * @param preview - The line and the text that would be sent, or null
 * @param gone - True after a run that was started without the help, because the line was no longer open
 */
import { inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { RATIO_URL } from '../../domain/constants/app-paths.constants';
import { CONVERSATION_PARAMETER, CURRENT_CONVERSATION } from '../../domain/constants/conversation.constants';
import { HELP_PREPARED_KEY, HELP_PREPARED_QUOTE_KEY } from '../../domain/constants/promise.constants';
import { HelpPreview } from '../../domain/models/promises/help-preview.interface';
import { PromiseHelp } from '../../domain/models/promises/promise-help.interface';

@Injectable({ providedIn: 'root' })
export class HelpRequestService {
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  private readonly shown = signal<HelpPreview | null>(null);
  private readonly dropped = signal(false);

  readonly preview = this.shown.asReadonly();
  readonly gone = this.dropped.asReadonly();

  ask(help: PromiseHelp): void {
    const key = help.quote === null ? HELP_PREPARED_KEY : HELP_PREPARED_QUOTE_KEY;
    const text = this.translate.instant(key, { matter: help.matter, quote: help.quote }) as string;
    this.shown.set({ promiseId: help.promiseId, text });
    this.dropped.set(false);
    void this.router.navigate([RATIO_URL], { queryParams: { [CONVERSATION_PARAMETER]: CURRENT_CONVERSATION } });
  }

  sent(preview: HelpPreview, helpDropped: boolean): void {
    if (this.shown() === preview) this.shown.set(null);
    this.dropped.set(helpDropped);
  }

  forgetGone(): void {
    this.dropped.set(false);
  }

  clear(): void {
    this.shown.set(null);
    this.dropped.set(false);
  }
}
