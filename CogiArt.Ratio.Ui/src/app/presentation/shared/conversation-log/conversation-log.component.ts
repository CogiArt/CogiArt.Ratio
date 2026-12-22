// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The conversation of the page's RunConversationService: the owner's and Ratio's messages run by run (pasted segments marked), a
 * confirmation card for every waiting call (app, tool, exactly the stored arguments, until when; Allow and Decline, enabled only while
 * the run waits and the conversation does not block them because cards just moved or are being read again, never focused by the page), the call notices (never with a retry button), why a run stopped and the run's memory part.
 * The log scrolls on its own; while the owner reads near the end, new content scrolls into view, but not while a card that was already shown still waits (content must not move under the
 * owner's click). Model text is shown by interpolation only.
 * @param emptyKey - The i18n key of the text shown while there is no run
 */
import { DatePipe } from '@angular/common';
import { afterRenderEffect, ChangeDetectionStrategy, Component, computed, ElementRef, inject, input, viewChild } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import {
  APPROVE,
  CALL_NOTICE_KEYS,
  DECISION_TRACE_KEYS,
  DECLINE,
  EXPIRY_TIME_FORMAT,
  FOLLOW_END_THRESHOLD_PX,
  OUTCOME_UNKNOWN,
  OWNER_ROLE,
  PASTED,
  STOP_REASON_KEYS,
  STOPPED,
} from '../../../domain/constants/run.constants';
import { CallNotice } from '../../../domain/models/runs/call-notice.interface';
import { DecisionTrace } from '../../../domain/models/runs/decision-trace.interface';
import { PendingConfirmation } from '../../../domain/models/runs/pending-confirmation.interface';
import { RunView } from '../../../domain/models/runs/run-view.interface';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { RunMemoryComponent } from '../../workplace/main/run-memory/run-memory.component';

const DEFAULT_EMPTY_KEY = 'ratio.chat.empty';

@Component({
  selector: 'ratio-conversation-log',
  imports: [TranslateModule, DatePipe, RunMemoryComponent],
  templateUrl: './conversation-log.component.html',
  styleUrl: './conversation-log.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConversationLogComponent {
  private readonly chatLog = viewChild.required<ElementRef<HTMLElement>>('chatLog');
  private followEnd = true;
  private shownItems = 0;
  private shownCards: readonly string[] = [];

  readonly conversation = inject(RunConversationService);
  readonly emptyKey = input(DEFAULT_EMPTY_KEY);
  readonly pasted = PASTED;
  readonly ownerRole = OWNER_ROLE;
  readonly approve = APPROVE;
  readonly decline = DECLINE;
  readonly expiryFormat = EXPIRY_TIME_FORMAT;
  readonly outcomeUnknown = OUTCOME_UNKNOWN;
  private readonly itemCount = computed(() =>
    this.conversation.runs().reduce(
      (count, run) =>
        count +
        run.messages.length +
        run.pending.length +
        run.callNotices.length +
        (this.conversation.decisions()[run.id]?.length ?? 0) +
        run.memory.offered.length +
        run.memory.stored.length +
        (run.status === STOPPED ? 1 : 0),
      0,
    ),
  );

  constructor() {
    afterRenderEffect(() => {
      const count = this.itemCount();
      const grew = count > this.shownItems;
      this.shownItems = count;
      const cards = this.conversation.runs().flatMap((run) => run.pending.map((pending) => pending.id));
      const aimed = cards.some((id) => this.shownCards.includes(id));
      this.shownCards = cards;
      if (grew && this.followEnd && !aimed) {
        this.scrollToEnd();
      }
    });
  }

  follow(): void {
    this.followEnd = true;
    this.shownCards = [];
  }

  onLogScroll(): void {
    const log = this.chatLog().nativeElement;
    this.followEnd = log.scrollHeight - log.scrollTop - log.clientHeight <= FOLLOW_END_THRESHOLD_PX;
  }

  callNoticeKey(notice: CallNotice): string {
    return CALL_NOTICE_KEYS[notice.kind];
  }

  tracesAt(run: RunView, position: number): readonly DecisionTrace[] {
    return (this.conversation.decisions()[run.id] ?? []).filter((trace) => trace.afterMessage === position);
  }

  traceKey(trace: DecisionTrace): string {
    return DECISION_TRACE_KEYS[trace.decision];
  }

  stopKey(run: RunView): string | null {
    return run.status === STOPPED ? STOP_REASON_KEYS[run.stopReason] : null;
  }

  distinctTitle(pending: PendingConfirmation): string | null {
    const title = pending.title?.trim() ?? '';
    return title.length > 0 && title !== pending.toolName ? title : null;
  }

  private scrollToEnd(): void {
    const log = this.chatLog().nativeElement;
    log.scrollTop = log.scrollHeight;
  }
}
