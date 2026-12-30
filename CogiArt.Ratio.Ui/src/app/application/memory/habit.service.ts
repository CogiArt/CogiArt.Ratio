// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The HTTP calls of the weekly reading for habits below the memory routes: its state with the shown habits, switching it on and off, the
 * owner's yes (answers the memory overview) and no with a reason, and deleting all of them.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { HabitRefusal, HABITS_SEGMENT } from '../../domain/constants/habit.constants';
import { NO_SEGMENT, OFF_SEGMENT, ON_SEGMENT, YES_SEGMENT } from '../../domain/constants/long-turn.constants';
import { MEMORY_PATH } from '../../domain/constants/memory.constants';
import { HabitState } from '../../domain/models/memory/habit-state.interface';
import { HabitYes } from '../../domain/models/memory/habit-yes.interface';
import { MemoryOverview } from '../../domain/models/memory/memory-overview.interface';

const PATH = `${MEMORY_PATH}/${HABITS_SEGMENT}`;

@Injectable({ providedIn: 'root' })
export class HabitService {
  private readonly http = inject(HttpClient);

  state(): Observable<HabitState> {
    return this.http.get<HabitState>(PATH);
  }

  switchTo(on: boolean): Observable<HabitState> {
    return this.http.post<HabitState>(`${PATH}/${on ? ON_SEGMENT : OFF_SEGMENT}`, {});
  }

  yes(habitId: string, answer: HabitYes): Observable<MemoryOverview> {
    return this.http.post<MemoryOverview>(`${PATH}/${habitId}/${YES_SEGMENT}`, answer);
  }

  no(habitId: string, reason: HabitRefusal): Observable<HabitState> {
    return this.http.post<HabitState>(`${PATH}/${habitId}/${NO_SEGMENT}`, { reason });
  }

  deleteAll(): Observable<HabitState> {
    return this.http.delete<HabitState>(PATH);
  }
}
