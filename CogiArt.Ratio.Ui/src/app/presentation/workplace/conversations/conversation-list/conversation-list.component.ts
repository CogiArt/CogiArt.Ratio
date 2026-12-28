// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The start page "Conversations": one card (the library's note card) per conversation in memory with its title, time, chips, one
 * sentence and, when the owner has something to do, what. A click on a card opens the conversation; a card itself never allows or
 * declines anything. Search and filter of the header narrow the cards. A card that does not work can be deleted for good, after a question. A hint says how long a conversation is kept.
 * @param emptyKey - The text while there is no conversation at all
 * @param opened - The conversation the owner opened
 */
import { ChangeDetectionStrategy, Component, inject, Injector, input, output, signal } from '@angular/core';
import { KcIconChatComponent, KcNoteCardComponent, KcPageTitleComponent } from '@cogiart/common/frame';
import { KcTimestampPipe } from '@cogiart/common/core';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { ConversationsStore } from '../../../../application/conversations/conversations.store';
import { CHAT_EMPTY_KEY, WORKING } from '../../../../domain/constants/run.constants';
import { chipsOf, sentenceOf, todoOf } from '../../../../domain/helpers/conversation-card.helper';
import { placeholderNumbers, shownText } from '../../../../domain/helpers/readable-names.helper';
import { ConversationOverview } from '../../../../domain/models/conversations/conversation-overview.interface';
import { NewConversationQuestionService } from '../../../shared/new-conversation-question.service';
import { uiLanguage } from '../../../shared/ui-language.helper';
import { ConversationText } from '../../../../domain/models/conversations/conversation-text.interface';

@Component({
  selector: 'ratio-conversation-list',
  imports: [TranslateModule, KcTimestampPipe, KcPageTitleComponent, KcNoteCardComponent, KcIconChatComponent],
  templateUrl: './conversation-list.component.html',
  styleUrl: './conversation-list.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConversationListComponent {
  protected readonly store = inject(ConversationsStore);
  private readonly translate = inject(TranslateService);

  readonly emptyKey = input(CHAT_EMPTY_KEY);
  readonly opened = output<ConversationOverview>();
  readonly deleted = output<string>();

  private readonly question = inject(NewConversationQuestionService);
  private readonly injector = inject(Injector);
  protected readonly working = WORKING;
  protected readonly deleteFailed = signal(false);

  protected readonly language = uiLanguage();
  protected readonly chipsOf = chipsOf;
  protected readonly todoOf = todoOf;

  protected sentenceText(conversation: ConversationOverview): string {
    const sentence = sentenceOf(conversation);
    if (typeof sentence !== 'string') return '';

    const numbers = placeholderNumbers([conversation.searchText]);
    return shownText(sentence, conversation.names, numbers, (key, params) => this.translate.instant(key, params), false);
  }

  protected sentenceKey(conversation: ConversationOverview): ConversationText | null {
    const sentence = sentenceOf(conversation);
    return typeof sentence === 'string' ? null : sentence;
  }

  protected remove(conversation: ConversationOverview, event: Event): void {
    event.stopPropagation();
    void this.question.askDelete(this.injector).then((confirmed) => {
      if (!confirmed) return;
      this.deleteFailed.set(false);
      this.store.remove(conversation.id).subscribe((done) => {
        if (done) this.deleted.emit(conversation.id);
        else this.deleteFailed.set(true);
      });
    });
  }

  protected reload(): void {
    this.store.load();
  }
}
