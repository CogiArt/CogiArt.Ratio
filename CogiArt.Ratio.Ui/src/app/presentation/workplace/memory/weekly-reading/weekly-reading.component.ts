// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The switch of the weekly reading on the memory page: what it does (said before it is switched on), who receives the messages, since
 * when it is on, the last reading, and deleting all guesses. The switch acts only on the owner's click and shows only what the server
 * answered; without a read state there is no switch. Switching off offers to delete the guesses.
 * @param busy - True while a change is on its way
 * @param failed - True after a change failed
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, Injector, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { KcRefuseHeldKeyDirective } from '@cogiart/common/core';
import { KcSectionHeaderComponent } from '@cogiart/common/frame';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { LongTurnStore } from '../../../../application/memory/long-turn.store';
import { FAILED_OUTCOMES, READING_OUTCOME_KEYS, ReadingOutcome } from '../../../../domain/constants/long-turn.constants';
import { LongTurnState } from '../../../../domain/models/memory/long-turn-state.interface';
import { NewConversationQuestionService } from '../../../shared/new-conversation-question.service';

@Component({
  selector: 'ratio-weekly-reading',
  imports: [TranslateModule, KcSectionHeaderComponent, KcRefuseHeldKeyDirective],
  templateUrl: './weekly-reading.component.html',
  styleUrl: './weekly-reading.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WeeklyReadingComponent implements OnInit {
  readonly store = inject(LongTurnStore);
  private readonly question = inject(NewConversationQuestionService);
  private readonly translate = inject(TranslateService);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private readonly languageChange = toSignal(this.translate.onLangChange);

  readonly busy = signal(false);
  readonly failed = signal(false);
  readonly since = computed(() => this.moment(this.store.state()?.sinceUtc ?? null));
  readonly last = computed(() => {
    const state = this.store.state();
    const reading = state?.lastReading;
    if (!reading) return null;
    // Switching off cancels a running reading, the record may still say it runs.
    const outcome: ReadingOutcome = !state.enabled && reading.outcome === 'Running' ? 'Cancelled' : reading.outcome;
    return {
      date: this.moment(reading.startedUtc),
      outcomeKey: READING_OUTCOME_KEYS[outcome],
      failed: FAILED_OUTCOMES.includes(outcome),
      leftOut: reading.leftOutByLimit,
    };
  });
  readonly hasGuesses = computed(() => this.total(this.store.state()) > 0);

  ngOnInit(): void {
    this.store.loadState();
  }

  toggle(event: Event): void {
    const box = event.target as HTMLInputElement;
    const on = box.checked;
    box.checked = !on;
    this.send(this.store.switchTo(on), (state) => {
      if (!on && this.total(state) > 0) this.remove();
    });
  }

  remove(): void {
    void this.question.askDeleteGuesses(this.injector).then((confirmed) => {
      if (confirmed) this.send(this.store.deleteAll());
    });
  }

  private send(request: Observable<LongTurnState>, then?: (state: LongTurnState) => void): void {
    this.busy.set(true);
    this.failed.set(false);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (state) => {
        this.busy.set(false);
        then?.(state);
      },
      error: () => {
        this.busy.set(false);
        this.failed.set(true);
        this.store.loadState();
      },
    });
  }

  private total(state: LongTurnState | null): number {
    return state ? state.counts.shown + state.counts.waiting + state.counts.declined : 0;
  }

  private moment(utc: string | null): string | null {
    this.languageChange();
    return utc === null ? null : new Intl.DateTimeFormat(this.translate.currentLang, { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(utc));
  }
}
