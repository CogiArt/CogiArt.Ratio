// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A finished conversation other than the current one, to read: its runs are read once and shown by the shared conversation log. It
 * has no request input (a request continues the current conversation only). A conversation the server no longer holds says so.
 * @param conversationId - The conversation to show
 */
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DestroyRef } from '@angular/core';
import { KcPageTitleComponent } from '@cogiart/common/frame';
import { TranslateModule } from '@ngx-translate/core';
import { forkJoin } from 'rxjs';
import { ConversationsStore } from '../../../../application/conversations/conversations.store';
import { RunConversationService } from '../../../../application/runs/run-conversation.service';
import { RunsService } from '../../../../application/runs/runs.service';
import { PANEL_EMPTY_KEY } from '../../../../domain/constants/panel.constants';
import { ConversationLogComponent } from '../../../shared/conversation-log/conversation-log.component';

@Component({
  selector: 'ratio-past-conversation',
  imports: [TranslateModule, KcPageTitleComponent, ConversationLogComponent],
  providers: [RunConversationService],
  templateUrl: './past-conversation.component.html',
  styleUrl: './past-conversation.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PastConversationComponent {
  private readonly store = inject(ConversationsStore);
  private readonly conversation = inject(RunConversationService);
  private readonly runs = inject(RunsService);
  private readonly destroyRef = inject(DestroyRef);
  private read = false;

  readonly conversationId = input.required<string>();

  protected readonly emptyKey = PANEL_EMPTY_KEY;
  protected readonly unreadable = signal(false);
  private readonly overview = computed(() => this.store.conversations().find((item) => item.id === this.conversationId()));
  protected readonly gone = computed(() => this.unreadable() || (this.store.loaded() && this.overview() === undefined));

  constructor() {
    effect(() => {
      const overview = this.overview();
      if (overview === undefined || this.read) return;
      this.read = true;
      untracked(() => this.show(overview.runIds));
    });
  }

  private show(runIds: readonly string[]): void {
    forkJoin(runIds.map((runId) => this.runs.read(runId, 0)))
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (views) => views.forEach((view) => this.conversation.append(view)),
        error: () => this.unreadable.set(true),
      });
  }
}
