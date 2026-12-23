// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Asks with the library's confirm dialog before New conversation discards a waiting confirmation.
 * @param injector - Of the asking page, so the dialog ends with it
 */
import { inject, Injectable, Injector } from '@angular/core';
import { KC_CONFIRM_DIALOG_TITLE_ID, KC_DIALOG_OPENER, KcConfirmDialogComponent } from '@cogiart/common/core/dialog';

const NEW_CONVERSATION_DIALOG = {
  titleKey: 'ratio.chat.new-discard.title',
  messageKey: 'ratio.chat.new-discard.message',
  confirmKey: 'ratio.chat.new-discard.confirm',
};

@Injectable({ providedIn: 'root' })
export class NewConversationQuestionService {
  private readonly dialogs = inject(KC_DIALOG_OPENER);

  ask(injector: Injector): Promise<boolean> {
    return this.dialogs
      .open(KcConfirmDialogComponent, {
        injector,
        titleId: KC_CONFIRM_DIALOG_TITLE_ID,
        configure: (dialog) => dialog.configure(NEW_CONVERSATION_DIALOG),
      })
      .result.then(
        () => true,
        () => false,
      );
  }
}
