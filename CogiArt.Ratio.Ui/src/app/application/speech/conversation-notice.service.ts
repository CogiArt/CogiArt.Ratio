// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether the notice before the first spoken conversation was read on this device: only when it was read and the version of its text
 * are kept, never the mode itself. One Ratio has one owner, so nothing is keyed by owner. It goes through the preference store of
 * CogiArt.Common, the app's one browser store; its closed list of keys does not know this one, so it is named here as such a key
 * (cookie-only-session.guard.spec.ts allows exactly this one). Without storage the notice is shown again.
 */
import { inject, Injectable } from '@angular/core';
import { KcStorageKey, PreferenceStorageService } from '@cogiart/common/core';
import { CONVERSATION_NOTICE_STORAGE_NAME, CONVERSATION_NOTICE_VERSION } from '../../domain/constants/spoken-conversation.constants';

const NOTICE_KEY = CONVERSATION_NOTICE_STORAGE_NAME as KcStorageKey;

@Injectable({ providedIn: 'root' })
export class ConversationNoticeService {
  private readonly storage = inject(PreferenceStorageService);

  read(): boolean {
    try {
      const stored = JSON.parse(this.storage.read(NOTICE_KEY) ?? 'null') as { version?: unknown } | null;
      return stored?.version === CONVERSATION_NOTICE_VERSION;
    } catch {
      return false;
    }
  }

  markRead(): void {
    this.storage.write(NOTICE_KEY, JSON.stringify({ version: CONVERSATION_NOTICE_VERSION, readOn: new Date().toISOString() }));
  }
}
