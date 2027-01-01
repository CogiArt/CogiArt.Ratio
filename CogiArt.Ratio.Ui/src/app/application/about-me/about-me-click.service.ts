// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether the owner clicked the button that saves what a conversation says to «About me». The address of the handover page alone proves
 * nothing: it can be reloaded, gone back to or opened by a link. A click counts once, for its conversation and for a short time; the
 * window of the click answers a page in another window. Without an answer nothing is saved.
 */
import { inject, Injectable } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { filter, map, Observable, of, race, take, timer } from 'rxjs';
import { ABOUT_ME_CLICK_ANSWER_MS, ABOUT_ME_CLICK_VALID_MS } from '../../domain/constants/about-me.constants';
import { ConversationChannelService } from '../panel/conversation-channel.service';

@Injectable({ providedIn: 'root' })
export class AboutMeClickService {
  private readonly channel = inject(ConversationChannelService);
  private clicked: { readonly conversationId: string; readonly at: number } | null = null;

  constructor() {
    this.channel.aboutMeAsked.pipe(takeUntilDestroyed()).subscribe((conversationId) => {
      if (this.spend(conversationId)) this.channel.announceAboutMeClicked(conversationId);
    });
    this.channel.emptied.pipe(takeUntilDestroyed()).subscribe(() => (this.clicked = null));
  }

  remember(conversationId: string): void {
    this.clicked = { conversationId, at: Date.now() };
  }

  /** Emits once: whether the owner just clicked for this conversation, in whichever window. */
  take(conversationId: string): Observable<boolean> {
    if (this.spend(conversationId)) return of(true);
    return new Observable<boolean>((observer) => {
      const answer = this.channel.aboutMeClicked.pipe(
        filter((id) => id === conversationId),
        map(() => true),
      );
      const subscription = race(answer, timer(ABOUT_ME_CLICK_ANSWER_MS).pipe(map(() => false)))
        .pipe(take(1))
        .subscribe(observer);
      this.channel.askForAboutMeClick(conversationId);
      return subscription;
    });
  }

  private spend(conversationId: string): boolean {
    const clicked = this.clicked;
    if (clicked?.conversationId !== conversationId) return false;
    this.clicked = null;
    return Date.now() - clicked.at <= ABOUT_ME_CLICK_VALID_MS;
  }
}
