// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The start page "Conversations": one card (the library's note card) per conversation in memory with its title, time, chips, one
 * sentence and, when the owner has something to do, what. A click on a card opens the conversation; a card itself never allows or
 * declines anything. Search and filter of the header narrow the cards. A hint says how long a conversation is kept.
 * @param emptyKey - The text while there is no conversation at all
 * @param opened - The conversation the owner opened
 */
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, input, output } from '@angular/core';
import { KcIconChatComponent, KcNoteCardComponent, KcPageTitleComponent } from '@cogiart/common/frame';
import { TranslateModule } from '@ngx-translate/core';
import { ConversationsStore } from '../../../../application/conversations/conversations.store';
import { CARD_TIME_FORMAT } from '../../../../domain/constants/conversation.constants';
import { CHAT_EMPTY_KEY } from '../../../../domain/constants/run.constants';
import { chipsOf, sentenceOf, todoOf } from '../../../../domain/helpers/conversation-card.helper';
import { ConversationOverview } from '../../../../domain/models/conversations/conversation-overview.interface';
import { ConversationText } from '../../../../domain/models/conversations/conversation-text.interface';

@Component({
  selector: 'ratio-conversation-list',
  imports: [TranslateModule, DatePipe, KcPageTitleComponent, KcNoteCardComponent, KcIconChatComponent],
  templateUrl: './conversation-list.component.html',
  styleUrl: './conversation-list.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConversationListComponent {
  protected readonly store = inject(ConversationsStore);

  readonly emptyKey = input(CHAT_EMPTY_KEY);
  readonly opened = output<ConversationOverview>();

  protected readonly timeFormat = CARD_TIME_FORMAT;
  protected readonly chipsOf = chipsOf;
  protected readonly todoOf = todoOf;

  protected sentenceText(conversation: ConversationOverview): string {
    const sentence = sentenceOf(conversation);
    return typeof sentence === 'string' ? sentence : '';
  }

  protected sentenceKey(conversation: ConversationOverview): ConversationText | null {
    const sentence = sentenceOf(conversation);
    return typeof sentence === 'string' ? null : sentence;
  }

  protected reload(): void {
    this.store.load();
  }
}
