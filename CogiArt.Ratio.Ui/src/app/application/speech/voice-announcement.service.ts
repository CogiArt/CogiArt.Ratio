// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells the other windows when this one starts to read aloud and when it stops, so they are silent meanwhile and keep their microphone
 * shut only that long; one for the window, whatever in it speaks. A window that is closed while it speaks says so as well.
 */
import { DestroyRef, DOCUMENT, effect, inject, Injectable, untracked } from '@angular/core';
import { SpeechOutputController } from '@cogiart/common/speech';
import { ConversationChannelService } from '../panel/conversation-channel.service';

const PAGE_HIDE_EVENT = 'pagehide';

@Injectable({ providedIn: 'root' })
export class VoiceAnnouncementService {
  constructor() {
    const output = inject(SpeechOutputController);
    const channel = inject(ConversationChannelService);
    const view = inject(DOCUMENT).defaultView;
    const onPageHide = (): void => {
      if (output.speaking()) channel.announceSpeakingEnded();
    };
    view?.addEventListener(PAGE_HIDE_EVENT, onPageHide);
    let spoke = false;
    effect(() => {
      const speaking = output.speaking();
      if (speaking && !spoke) untracked(() => channel.announceSpeaking());
      if (!speaking && spoke) untracked(() => channel.announceSpeakingEnded());
      spoke = speaking;
    });
    inject(DestroyRef).onDestroy(() => {
      view?.removeEventListener(PAGE_HIDE_EVENT, onPageHide);
      if (spoke) channel.announceSpeakingEnded();
    });
  }
}
