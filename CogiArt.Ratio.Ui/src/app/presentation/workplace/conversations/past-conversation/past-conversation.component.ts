// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A finished conversation other than the current one, to read: its runs are read once and shown by the shared conversation log. It
 * has no request input (a request continues the current conversation only). A conversation the server no longer holds says so; any other failed read (of the runs or
 * of the list) says it could not be loaded and offers to try again.
 * @param conversationId - The conversation to show
 * @param titled - False where the surrounding head already names what is shown
 */
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DestroyRef } from '@angular/core';
import { KcPageTitleComponent } from '@cogiart/common/frame';
import { TranslateModule } from '@ngx-translate/core';
import { forkJoin } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { ConversationsStore } from '../../../../application/conversations/conversations.store';
import { RunConversationService } from '../../../../application/runs/run-conversation.service';
import { RunsService } from '../../../../application/runs/runs.service';
import { PANEL_EMPTY_KEY } from '../../../../domain/constants/panel.constants';
import { HTTP_NOT_FOUND } from '../../../../domain/constants/run.constants';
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
  readonly titled = input(true);

  protected readonly emptyKey = PANEL_EMPTY_KEY;
  private readonly missing = signal(false);
  private readonly readFailed = signal(false);
  private readonly overview = computed(() => this.store.conversations().find((item) => item.id === this.conversationId()));
  protected readonly gone = computed(() => this.missing() || (this.store.loaded() && this.overview() === undefined));
  protected readonly unreadable = computed(() => this.readFailed() || (!this.store.loaded() && this.store.failed()));

  constructor() {
    effect(() => {
      const overview = this.overview();
      if (overview === undefined || this.read) return;
      this.read = true;
      untracked(() => this.show(overview.runIds));
    });
  }

  protected retry(): void {
    const overview = this.overview();
    this.readFailed.set(false);
    if (overview === undefined) {
      this.store.load();
    } else {
      this.show(overview.runIds);
    }
  }

  private show(runIds: readonly string[]): void {
    forkJoin(runIds.map((runId) => this.runs.read(runId, 0)))
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (views) => views.forEach((view) => this.conversation.append(view)),
        error: (error: unknown) => {
          const flag = error instanceof HttpErrorResponse && error.status === HTTP_NOT_FOUND ? this.missing : this.readFailed;
          flag.set(true);
        },
      });
  }
}
