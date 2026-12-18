// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Main page "Regista": the conversation with the orchestrator. The owner types a request; the page shows the owner's and Regista's
 * messages run by run, a confirmation card for every tool call that waits (app, tool, exactly the stored arguments, until when; buttons
 * Allow and Decline, the only way a waiting call runs; a new request waits until every card is decided), the notices about missing connections or model, and why a run stopped. Model
 * text is shown by interpolation only. "New conversation" forgets the context of the earlier runs.
 * @param runs - The runs of this conversation, oldest first
 * @param busy - True while a request or a decision is being worked on
 * @param errorKey - The i18n key of the last failure, or null
 */
import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslateModule } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import {
  APPROVE,
  ConfirmationDecision,
  DECLINE,
  ERROR_BUSY_KEY,
  ERROR_FAILED_KEY,
  ERROR_MESSAGE_INVALID_KEY,
  ERROR_NOT_FOUND_KEY,
  EXPIRY_TIME_FORMAT,
  HTTP_BAD_REQUEST,
  HTTP_CONFLICT,
  HTTP_NOT_FOUND,
  NOTICE_KEYS,
  OWNER_ROLE,
  STOP_REASON_KEYS,
  STOPPED,
} from './run.constants';
import { ConnectionNotice } from './connection-notice.interface';
import { PendingConfirmation } from './pending-confirmation.interface';
import { RunView } from './run-view.interface';
import { RunsService } from './runs.service';

@Component({
  selector: 'regista-main-page',
  imports: [TranslateModule, FormsModule, DatePipe],
  templateUrl: './main-page.component.html',
  styleUrl: './main-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MainPageComponent {
  private readonly service = inject(RunsService);

  readonly runs = signal<RunView[]>([]);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly draft = signal('');
  readonly ownerRole = OWNER_ROLE;
  readonly approve = APPROVE;
  readonly decline = DECLINE;
  readonly expiryFormat = EXPIRY_TIME_FORMAT;
  readonly notices = computed<ConnectionNotice[]>(() => this.runs().at(-1)?.notices ?? []);
  readonly waiting = computed(() => this.runs().some((run) => run.pending.length > 0));
  readonly canSend = computed(() => !this.busy() && !this.waiting() && this.draft().trim().length > 0);

  noticeKey(notice: ConnectionNotice): string {
    return NOTICE_KEYS[notice.kind];
  }

  stopKey(run: RunView): string | null {
    return run.status === STOPPED ? STOP_REASON_KEYS[run.stopReason] : null;
  }

  send(): void {
    const message = this.draft().trim();
    if (!this.canSend()) {
      return;
    }

    const previous = this.runs().at(-1)?.id ?? null;
    this.track(this.service.start(message, previous), (view) => {
      this.runs.update((runs) => [...runs, view]);
      this.draft.set('');
    });
  }

  decide(run: RunView, pending: PendingConfirmation, decision: ConfirmationDecision): void {
    if (this.busy()) {
      return;
    }

    this.track(
      this.service.decide(run.id, pending.id, decision),
      (view) => this.runs.update((runs) => runs.map((existing) => (existing.id === view.id ? view : existing))),
      () => this.runs.update((runs) => runs.map((existing) => (existing.id === run.id ? { ...existing, pending: [] } : existing))),
    );
  }

  startOver(): void {
    this.runs.set([]);
    this.errorKey.set(null);
  }

  private track(request: Observable<RunView>, done: (view: RunView) => void, notFound?: () => void): void {
    this.busy.set(true);
    this.errorKey.set(null);
    request.subscribe({
      next: (view) => {
        done(view);
        this.busy.set(false);
      },
      error: (error: unknown) => {
        this.errorKey.set(this.errorKeyOf(error));
        if (error instanceof HttpErrorResponse && error.status === HTTP_NOT_FOUND) {
          notFound?.();
        }

        this.busy.set(false);
      },
    });
  }

  private errorKeyOf(error: unknown): string {
    const status = error instanceof HttpErrorResponse ? error.status : 0;
    if (status === HTTP_CONFLICT) {
      return ERROR_BUSY_KEY;
    }

    if (status === HTTP_BAD_REQUEST) {
      return ERROR_MESSAGE_INVALID_KEY;
    }

    return status === HTTP_NOT_FOUND ? ERROR_NOT_FOUND_KEY : ERROR_FAILED_KEY;
  }
}
