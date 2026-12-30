// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The weekly reading for habits as one memory page shows it, shared by the cards and the switch (provided by the page, gone with it). A
 * failed read leaves the state unknown, so no switch position is claimed; the cards already shown stay. An answer that a later request
 * overtook is not shown, the state is read anew instead, as after a request that failed. Every state that arrives also sets the number at the navigation.
 * @param state - The last state, or null before it loaded and after a failed read
 * @param habits - The shown habits
 * @param failed - True when the state could not be read
 * @param gone - True after an answer hit a habit that is not there any more
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable, tap } from 'rxjs';
import { HabitRefusal } from '../../domain/constants/habit.constants';
import { HabitState } from '../../domain/models/memory/habit-state.interface';
import { MemoryHabit } from '../../domain/models/memory/memory-habit.interface';
import { HabitService } from './habit.service';
import { MemoryService } from './memory.service';

@Injectable()
export class HabitStore {
  private readonly service = inject(HabitService);
  private readonly memory = inject(MemoryService);
  private readonly destroyRef = inject(DestroyRef);
  private epoch = 0;

  private readonly current = signal<HabitState | null>(null);
  private readonly listed = signal<readonly MemoryHabit[]>([]);
  readonly state = this.current.asReadonly();
  readonly habits = this.listed.asReadonly();
  readonly failed = signal(false);
  readonly gone = signal(false);

  load(): void {
    const epoch = ++this.epoch;
    this.service
      .state()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (state) => {
          if (epoch === this.epoch) this.take(state);
        },
        error: () => {
          if (epoch !== this.epoch) return;
          this.current.set(null);
          this.failed.set(true);
        },
      });
  }

  switchTo(on: boolean): Observable<HabitState> {
    return this.answering(this.service.switchTo(on));
  }

  deleteAll(): Observable<HabitState> {
    return this.answering(this.service.deleteAll());
  }

  no(habitId: string, reason: HabitRefusal): Observable<HabitState> {
    return this.answering(this.service.no(habitId, reason)).pipe(tap(() => this.answered(habitId)));
  }

  /** After the owner's yes: the habit leaves the list and the state is read anew. */
  kept(habitId: string): void {
    this.answered(habitId);
    this.load();
  }

  missing(habitId: string): void {
    this.answered(habitId);
    this.gone.set(true);
    this.load();
  }

  private answered(habitId: string): void {
    this.gone.set(false);
    this.list(this.listed().filter((habit) => habit.id !== habitId));
  }

  private answering(request: Observable<HabitState>): Observable<HabitState> {
    const epoch = ++this.epoch;
    return request.pipe(
      tap({
        next: (state) => {
          if (epoch === this.epoch) this.take(state);
          else this.load();
        },
        // The request may have overtaken a read, whose answer is dropped then.
        error: () => this.load(),
      }),
    );
  }

  private take(state: HabitState): void {
    this.current.set(state);
    this.failed.set(false);
    this.list(state.habits);
  }

  private list(habits: readonly MemoryHabit[]): void {
    this.listed.set(habits);
    this.memory.heardHabits(habits.length);
  }
}
