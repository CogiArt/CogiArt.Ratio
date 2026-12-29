// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The conversations as the header and the start page see them: the list of the server, the search text and the filter of the header.
 * load() reads the list again and drops an older answer that arrives late; while a conversation works it is read again by itself,
 * and once after the first waiting card ran out. reset() empties everything after a sign-out or when the session ends.
 * @param conversations - The list, newest and unfinished first
 * @param keptDays - How many days after its last message a conversation is deleted
 * @param recordDays - How many days an entry of the record of actions stays
 * @param loaded - True once a list arrived
 * @param failed - True when the last read failed
 * @param query - The search text of the header
 * @param filter - The filter of the header
 */
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import {
  ConversationFilter,
  FILTER_ALL,
  LIST_REFRESH_AFTER_EXPIRY_MS,
  LIST_REFRESH_WORKING_MS,
} from '../../domain/constants/conversation.constants';
import { WORKING } from '../../domain/constants/run.constants';
import { visibleConversations } from '../../domain/helpers/conversation-card.helper';
import { ConversationList } from '../../domain/models/conversations/conversation-list.interface';
import { ConversationOverview } from '../../domain/models/conversations/conversation-overview.interface';
import { ConversationsService } from './conversations.service';

@Injectable({ providedIn: 'root' })
export class ConversationsStore {
  private readonly service = inject(ConversationsService);
  private timer: ReturnType<typeof setTimeout> | undefined;
  private epoch = 0;

  readonly conversations = signal<readonly ConversationOverview[]>([]);
  readonly keptDays = signal<number | null>(null);
  readonly recordDays = signal<number | null>(null);
  readonly loaded = signal(false);
  readonly failed = signal(false);
  readonly query = signal('');
  readonly filter = signal<ConversationFilter>(FILTER_ALL);
  readonly visible = computed(() => visibleConversations(this.conversations(), this.query(), this.filter()));

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  load(background = false): void {
    const epoch = ++this.epoch;
    this.service.list(background).subscribe({
      next: (list) => {
        if (epoch !== this.epoch) return;
        this.take(list);
      },
      error: () => {
        if (epoch === this.epoch) this.failed.set(true);
      },
    });
  }

  /** Deletes the conversation for good and reads the list again; false when the server refused. */
  remove(id: string): Observable<boolean> {
    return this.service.remove(id).pipe(
      map(() => true),
      catchError(() => of(false)),
      tap(() => this.load()),
    );
  }

  reset(): void {
    this.epoch++;
    clearTimeout(this.timer);
    this.conversations.set([]);
    this.keptDays.set(null);
    this.recordDays.set(null);
    this.loaded.set(false);
    this.failed.set(false);
    this.query.set('');
    this.filter.set(FILTER_ALL);
  }

  private take(list: ConversationList): void {
    this.conversations.set(list.conversations);
    this.keptDays.set(list.keptDays);
    this.recordDays.set(list.recordDays);
    this.loaded.set(true);
    this.failed.set(false);
    this.schedule(list.conversations);
  }

  private schedule(conversations: readonly ConversationOverview[]): void {
    clearTimeout(this.timer);
    if (conversations.some((conversation) => conversation.status === WORKING)) {
      this.timer = setTimeout(() => this.load(), LIST_REFRESH_WORKING_MS);
      return;
    }

    const expiries = conversations.flatMap((conversation) => (conversation.decideByUtc ? [Date.parse(conversation.decideByUtc)] : []));
    if (expiries.length > 0) {
      const wait = Math.max(Math.min(...expiries) - Date.now(), 0) + LIST_REFRESH_AFTER_EXPIRY_MS;
      this.timer = setTimeout(() => this.load(), wait);
    }
  }
}
