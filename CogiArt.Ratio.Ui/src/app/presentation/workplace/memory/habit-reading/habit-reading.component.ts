// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The switch of the weekly reading for habits on the memory page: what it does (said before it is switched on), what it cannot promise,
 * who receives the messages, since when it is on, how the last reading ended, whether it stopped itself, and deleting all supposed
 * habits. The switch acts only on the owner's click and shows only what the server answered; without a read state there is no switch.
 * Switching off offers to delete what was found. The cards above load the state (<ratio-memory-habits>).
 * @param busy - True while a change is on its way
 * @param failed - True after a change failed
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, Injector, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { KcRefuseHeldKeyDirective } from '@cogiart/common/core';
import { KcSectionHeaderComponent } from '@cogiart/common/frame';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { HabitStore } from '../../../../application/memory/habit.store';
import { HabitReading } from '../../../../domain/models/memory/habit-reading.interface';
import { HabitState } from '../../../../domain/models/memory/habit-state.interface';
import { NewConversationQuestionService } from '../../../shared/new-conversation-question.service';

const COMPLETED_KEY = 'ratio.memory.habits.reading.last-completed';
const RUNNING_KEY = 'ratio.memory.habits.reading.last-running';
const ENDED_KEY = 'ratio.memory.habits.reading.last-ended';

@Component({
  selector: 'ratio-habit-reading',
  imports: [TranslateModule, KcSectionHeaderComponent, KcRefuseHeldKeyDirective],
  templateUrl: './habit-reading.component.html',
  styleUrl: './habit-reading.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HabitReadingComponent {
  readonly store = inject(HabitStore);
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
    return {
      date: this.moment(reading.startedUtc),
      key: this.keyOf(reading),
      // Switched off, the end of a reading is what the owner wanted.
      failed: state.enabled && !reading.completed && !reading.running,
      leftOut: reading.leftOut,
    };
  });

  toggle(event: Event): void {
    const box = event.target as HTMLInputElement;
    const on = box.checked;
    box.checked = !on;
    this.send(this.store.switchTo(on), (state) => {
      if (!on && this.total(state) > 0) this.remove();
    });
  }

  remove(): void {
    void this.question.askDeleteHabits(this.injector).then((confirmed) => {
      if (confirmed) this.send(this.store.deleteAll());
    });
  }

  total(state: HabitState): number {
    return state.habits.length + state.waiting + state.declined;
  }

  private keyOf(reading: HabitReading): string {
    if (reading.completed) return COMPLETED_KEY;
    return reading.running ? RUNNING_KEY : ENDED_KEY;
  }

  private send(request: Observable<HabitState>, then?: (state: HabitState) => void): void {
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
        this.store.load();
      },
    });
  }

  private moment(utc: string | null): string | null {
    this.languageChange();
    return utc === null ? null : new Intl.DateTimeFormat(this.translate.currentLang, { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(utc));
  }
}
