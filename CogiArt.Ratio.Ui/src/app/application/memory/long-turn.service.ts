// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The HTTP calls of the weekly reading below the memory routes: its state, switching it on and off, the shown guesses, the owner's yes
 * (answers the memory overview) and no, and deleting all guesses.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { GUESSES_SEGMENT, LONG_TURNS_SEGMENT, NO_SEGMENT, OFF_SEGMENT, ON_SEGMENT, YES_SEGMENT } from '../../domain/constants/long-turn.constants';
import { MEMORY_PATH } from '../../domain/constants/memory.constants';
import { GuessList } from '../../domain/models/memory/guess-list.interface';
import { GuessYes } from '../../domain/models/memory/guess-yes.interface';
import { LongTurnState } from '../../domain/models/memory/long-turn-state.interface';
import { MemoryOverview } from '../../domain/models/memory/memory-overview.interface';

const PATH = `${MEMORY_PATH}/${LONG_TURNS_SEGMENT}`;

@Injectable({ providedIn: 'root' })
export class LongTurnService {
  private readonly http = inject(HttpClient);

  state(): Observable<LongTurnState> {
    return this.http.get<LongTurnState>(PATH);
  }

  switchTo(on: boolean): Observable<LongTurnState> {
    return this.http.post<LongTurnState>(`${PATH}/${on ? ON_SEGMENT : OFF_SEGMENT}`, {});
  }

  guesses(): Observable<GuessList> {
    return this.http.get<GuessList>(`${PATH}/${GUESSES_SEGMENT}`);
  }

  yes(guessId: string, answer: GuessYes): Observable<MemoryOverview> {
    return this.http.post<MemoryOverview>(`${PATH}/${GUESSES_SEGMENT}/${guessId}/${YES_SEGMENT}`, answer);
  }

  no(guessId: string): Observable<GuessList> {
    return this.http.post<GuessList>(`${PATH}/${GUESSES_SEGMENT}/${guessId}/${NO_SEGMENT}`, {});
  }

  deleteAll(): Observable<LongTurnState> {
    return this.http.delete<LongTurnState>(`${PATH}/${GUESSES_SEGMENT}`);
  }
}
