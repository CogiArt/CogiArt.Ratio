// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Which other windows record right now, as they announced it on the conversation channel; one per window. A recording counts until its
 * window says it ended, at most OTHER_RECORDING_TIMEOUT_MS after its last announcement (a closed window says nothing). A window that
 * opens while another one already records does not learn about it.
 * @param id - The random id of the recorder of another window
 */
import { inject, Injectable } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { OTHER_RECORDING_TIMEOUT_MS } from '../../domain/constants/voice.constants';
import { ConversationChannelService } from '../panel/conversation-channel.service';

@Injectable({ providedIn: 'root' })
export class OtherRecordingsService {
  private readonly deadlines = new Map<string, number>();

  constructor() {
    const channel = inject(ConversationChannelService);
    channel.recordingStarted.pipe(takeUntilDestroyed()).subscribe((id) => this.deadlines.set(id, Date.now() + OTHER_RECORDING_TIMEOUT_MS));
    channel.recordingEnded.pipe(takeUntilDestroyed()).subscribe((id) => this.deadlines.delete(id));
  }

  active(): boolean {
    return [...this.deadlines.values()].some((deadline) => deadline > Date.now());
  }
}
