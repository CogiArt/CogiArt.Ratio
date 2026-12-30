// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Asks with the library's confirm dialog before New conversation discards a waiting confirmation, and before a conversation is
 * deleted, and before the record of actions or all guesses or supposed habits of the weekly readings are deleted.
 * @param injector - Of the asking page, so the dialog ends with it
 */
import { inject, Injectable, Injector } from '@angular/core';
import { KC_CONFIRM_DIALOG_TITLE_ID, KC_DIALOG_OPENER, KcConfirmDialogComponent } from '@cogiart/common/core/dialog';

const NEW_CONVERSATION_DIALOG = {
  titleKey: 'ratio.chat.new-discard.title',
  messageKey: 'ratio.chat.new-discard.message',
  confirmKey: 'ratio.chat.new-discard.confirm',
};
const DELETE_CONVERSATION_DIALOG = {
  titleKey: 'ratio.conversations.delete-question.title',
  messageKey: 'ratio.conversations.delete-question.message',
  confirmKey: 'ratio.conversations.delete-question.confirm',
};

const DELETE_RECORD_DIALOG = {
  titleKey: 'ratio.memory.record.delete-question.title',
  messageKey: 'ratio.memory.record.delete-question.message',
  confirmKey: 'ratio.memory.record.delete-question.confirm',
};

const DELETE_GUESSES_DIALOG = {
  titleKey: 'ratio.memory.weekly.delete-question.title',
  messageKey: 'ratio.memory.weekly.delete-question.message',
  confirmKey: 'ratio.memory.weekly.delete-question.confirm',
};

const DELETE_HABITS_DIALOG = {
  titleKey: 'ratio.memory.habits.delete-question.title',
  messageKey: 'ratio.memory.habits.delete-question.message',
  confirmKey: 'ratio.memory.weekly.delete-question.confirm',
};

@Injectable({ providedIn: 'root' })
export class NewConversationQuestionService {
  private readonly dialogs = inject(KC_DIALOG_OPENER);

  ask(injector: Injector): Promise<boolean> {
    return this.confirm(injector, NEW_CONVERSATION_DIALOG);
  }

  /** Asks before a conversation is deleted for good. */
  askDelete(injector: Injector): Promise<boolean> {
    return this.confirm(injector, DELETE_CONVERSATION_DIALOG);
  }

  /** Asks before the record of actions is deleted. */
  askDeleteRecord(injector: Injector): Promise<boolean> {
    return this.confirm(injector, DELETE_RECORD_DIALOG);
  }

  /** Asks before all guesses of the weekly reading are deleted. */
  askDeleteGuesses(injector: Injector): Promise<boolean> {
    return this.confirm(injector, DELETE_GUESSES_DIALOG);
  }

  /** Asks before all supposed habits are deleted. */
  askDeleteHabits(injector: Injector): Promise<boolean> {
    return this.confirm(injector, DELETE_HABITS_DIALOG);
  }

  private confirm(injector: Injector, texts: typeof NEW_CONVERSATION_DIALOG): Promise<boolean> {
    return this.dialogs
      .open(KcConfirmDialogComponent, {
        injector,
        titleId: KC_CONFIRM_DIALOG_TITLE_ID,
        configure: (dialog) => dialog.configure(texts),
      })
      .result.then(
        () => true,
        () => false,
      );
  }
}
