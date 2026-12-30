// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The record of actions on the memory page: what is in it and what is not, how many entries it holds and how long one stays, and
 * deleting it after a question. No entry is shown. Inside a frame around several apps the deletion is closed, so a sentence and a link
 * to Ratio's own memory page stand in place of the button.
 * @param record - The count and the period, or null before they loaded
 * @param failed - True after the record could not be read or deleted
 * @param busy - True while the deletion is on its way
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, Injector, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { safeWebAddress } from '@cogiart/common/core';
import { KC_FRAME_OUTSIDE, KcSectionHeaderComponent } from '@cogiart/common/frame';
import { TranslateModule } from '@ngx-translate/core';
import { ActionRecordService } from '../../../../application/memory/action-record.service';
import { MEMORY_URL } from '../../../../domain/constants/app-paths.constants';
import { ActionRecord } from '../../../../domain/models/memory/action-record.interface';
import { NewConversationQuestionService } from '../../../shared/new-conversation-question.service';

@Component({
  selector: 'ratio-action-record',
  imports: [TranslateModule, KcSectionHeaderComponent],
  templateUrl: './action-record.component.html',
  styleUrl: './action-record.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ActionRecordComponent implements OnInit {
  private readonly service = inject(ActionRecordService);
  private readonly question = inject(NewConversationQuestionService);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private readonly outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  private readonly origin = safeWebAddress(this.outside?.ownAddress ?? null);

  protected readonly framed = this.outside !== null;
  protected readonly ownPage = this.origin === null ? null : this.origin + MEMORY_URL;

  readonly record = signal<ActionRecord | null>(null);
  readonly failed = signal(false);
  readonly busy = signal(false);

  ngOnInit(): void {
    this.service
      .summary()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: (record) => this.record.set(record), error: () => this.failed.set(true) });
  }

  remove(): void {
    void this.question.askDeleteRecord(this.injector).then((confirmed) => {
      if (!confirmed) return;
      this.busy.set(true);
      this.failed.set(false);
      this.service
        .delete()
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: (record) => {
            this.busy.set(false);
            this.record.set(record);
          },
          error: () => {
            this.busy.set(false);
            this.failed.set(true);
          },
        });
    });
  }
}
