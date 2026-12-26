// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The HTTP call of the list of conversations.
 * @param background - True when nobody asked for it, so it does not count as use of the session
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { kcBackgroundContext } from '@cogiart/common/core';
import { Observable } from 'rxjs';
import { CONVERSATIONS_PATH } from '../../domain/constants/conversation.constants';
import { ConversationList } from '../../domain/models/conversations/conversation-list.interface';

@Injectable({ providedIn: 'root' })
export class ConversationsService {
  private readonly http = inject(HttpClient);

  list(background = false): Observable<ConversationList> {
    return this.http.get<ConversationList>(CONVERSATIONS_PATH, { context: kcBackgroundContext(background) });
  }

  remove(id: string): Observable<void> {
    return this.http.delete<void>(`${CONVERSATIONS_PATH}/${encodeURIComponent(id)}`);
  }
}
