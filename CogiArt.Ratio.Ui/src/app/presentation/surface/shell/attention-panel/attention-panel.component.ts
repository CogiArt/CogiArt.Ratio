// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The content of the header bell: the conversations that wait for the owner's yes, those where an app has to be checked and what is
 * missing before the next request. Every entry is a real state; the panel decides nothing, it only leads to the place.
 * @param waiting - Conversations with a waiting card
 * @param toCheck - Conversations where a write may or may not have happened
 * @param notices - What is missing before the next request
 * @param opened - The conversation the owner chose
 * @param openSettings - The settings section a notice leads to
 */
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { RATIO_URL } from '../../../../domain/constants/app-paths.constants';
import { SettingsSection } from '../../../../domain/constants/settings-sections.constants';
import { ConversationOverview } from '../../../../domain/models/conversations/conversation-overview.interface';
import { ConnectionNotice } from '../../../../domain/models/runs/connection-notice.interface';
import { ConnectionNoticesComponent } from '../../../shared/connection-notices/connection-notices.component';

@Component({
  selector: 'ratio-attention-panel',
  imports: [TranslateModule, ConnectionNoticesComponent],
  templateUrl: './attention-panel.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AttentionPanelComponent {
  readonly waiting = input.required<readonly ConversationOverview[]>();
  readonly toCheck = input.required<readonly ConversationOverview[]>();
  readonly notices = input.required<readonly ConnectionNotice[]>();
  readonly opened = output<ConversationOverview>();
  readonly openSettings = output<SettingsSection>();

  protected readonly conversationUrl = RATIO_URL;

  protected open(event: Event, conversation: ConversationOverview): void {
    event.preventDefault();
    this.opened.emit(conversation);
  }
}
