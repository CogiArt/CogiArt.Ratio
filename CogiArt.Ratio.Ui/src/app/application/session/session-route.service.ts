// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps the page the owner sees in step with the session state: the library's cards and the 401 interceptor only change the state, so
 * this service navigates. A session that ended (state SignedOut or SetupRequired) leads from any page to the sign-in or the setup
 * page with the page the owner was on (several calls that fail together navigate once, because the auth pages never navigate away
 * from themselves); a sign-in or setup that succeeded leads from the auth page to the page the owner wanted. Created once by the root
 * component. Inside the client shell the bar page and the chat panel are left where they are: they show the session state themselves.
 * The page a browser comes back to from the house is never left from here: it goes on by itself after it finished the sign-in.
 * The confirmation in its own window is never left either: signed out, its page leads to the sign-in itself, with its own way back.
 * A sign-in or setup done on an auth page is announced to the other windows, and every window reads the session state again when
 * another one announces it. A sign-out in another window ends the session here too (kcFollowSignOutWindows). When the session ends it also empties the list of conversations.
 */
import { effect, inject, Injectable, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { kcFollowSignOutWindows, SessionStateName, SessionStateService } from '@cogiart/common/auth';
import { KcShellHostService } from '@cogiart/common/core';
import { MemoryService } from '../memory/memory.service';
import { ConversationsStore } from '../conversations/conversations.store';
import { ConversationChannelService } from '../panel/conversation-channel.service';
import { BAR_URL, LOGIN_URL, PANEL_URL, RETURN_URL_PARAMETER, SETUP_URL } from '../../domain/constants/app-paths.constants';
import { isAuthPageUrl, isConfirmPageUrl, isReturnPageUrl, isSetupPageUrl, isUrlOfPage, safeReturnUrl } from '../../domain/helpers/return-url.helper';

const SIGNED_IN: SessionStateName = 'SignedIn';
const SETUP_REQUIRED: SessionStateName = 'SetupRequired';
const SHELL_PAGE_URLS: readonly string[] = [BAR_URL, PANEL_URL];

@Injectable({ providedIn: 'root' })
export class SessionRouteService {
  private readonly session = inject(SessionStateService);
  private readonly router = inject(Router);
  private readonly host = inject(KcShellHostService);
  private readonly channel = inject(ConversationChannelService);
  private readonly conversations = inject(ConversationsStore);
  private readonly memory = inject(MemoryService);

  private last: SessionStateName | null = null;

  constructor() {
    kcFollowSignOutWindows();
    this.channel.signedIn.pipe(takeUntilDestroyed()).subscribe(() => this.session.load().subscribe());
    effect(() => {
      const name = this.session.state()?.state;
      if (name !== undefined) {
        untracked(() => this.follow(name));
      }
    });
  }

  private follow(name: SessionStateName): void {
    const signedInNow = name === SIGNED_IN && this.last !== SIGNED_IN;
    this.last = name;
    if (name !== SIGNED_IN) {
      this.conversations.reset();
      this.memory.forgetOpen();
    }
    const url = this.pageUrl();
    if (isConfirmPageUrl(url)) return;
    if (isReturnPageUrl(url)) {
      if (signedInNow) this.channel.announceSignedIn();
      return;
    }
    if (this.host.isHosted() && SHELL_PAGE_URLS.some((page) => isUrlOfPage(url, page))) return;
    const onAuthPage = isAuthPageUrl(url);
    const onSetupPage = isSetupPageUrl(url);
    if (name === SIGNED_IN && onAuthPage) {
      this.channel.announceSignedIn();
      void this.router.navigateByUrl(safeReturnUrl(this.router.parseUrl(url).queryParams[RETURN_URL_PARAMETER]));
    } else if (name === SETUP_REQUIRED && !onSetupPage) {
      void this.router.navigateByUrl(SETUP_URL);
    } else if (name !== SIGNED_IN && name !== SETUP_REQUIRED) {
      if (onSetupPage) {
        void this.router.navigateByUrl(LOGIN_URL);
      } else if (!onAuthPage) {
        void this.router.navigate([LOGIN_URL], { queryParams: { [RETURN_URL_PARAMETER]: safeReturnUrl(url) } });
      }
    }
  }

  private pageUrl(): string {
    const navigation = this.router.currentNavigation();
    return navigation ? this.router.serializeUrl(navigation.finalUrl ?? navigation.extractedUrl) : this.router.url;
  }
}
