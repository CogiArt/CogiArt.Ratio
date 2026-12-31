// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Which other windows record right now, as they announced it on the conversation channel; one per window. A recording counts until its
 * window says it ended, at most OTHER_RECORDING_TIMEOUT_MS after its last announcement (a closed window says nothing). A window that
 * opens while another one already records does not learn about it.
 * active is a signal read, so a view that asks it follows.
 * @param id - The random id of the recorder of another window
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { OTHER_RECORDING_TIMEOUT_MS } from '../../domain/constants/voice.constants';
import { ConversationChannelService } from '../panel/conversation-channel.service';

@Injectable({ providedIn: 'root' })
export class OtherRecordingsService {
  private readonly recording = signal<ReadonlySet<string>>(new Set());
  private readonly timers = new Map<string, ReturnType<typeof setTimeout>>();

  constructor() {
    const channel = inject(ConversationChannelService);
    channel.recordingStarted.pipe(takeUntilDestroyed()).subscribe((id) => this.begin(id));
    channel.recordingEnded.pipe(takeUntilDestroyed()).subscribe((id) => this.end(id));
    inject(DestroyRef).onDestroy(() => this.timers.forEach((timer) => clearTimeout(timer)));
  }

  active(): boolean {
    return this.recording().size > 0;
  }

  private begin(id: string): void {
    clearTimeout(this.timers.get(id));
    this.timers.set(id, setTimeout(() => this.end(id), OTHER_RECORDING_TIMEOUT_MS));
    this.recording.update((ids) => new Set([...ids, id]));
  }

  private end(id: string): void {
    clearTimeout(this.timers.get(id));
    this.timers.delete(id);
    this.recording.update((ids) => new Set([...ids].filter((other) => other !== id)));
  }
}
