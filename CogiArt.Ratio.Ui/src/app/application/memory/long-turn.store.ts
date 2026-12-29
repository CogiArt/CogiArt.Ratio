// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The weekly reading as one memory page shows it, shared by the guesses and the switch (provided by the page, gone with it). A failed
 * read leaves the state unknown, so no switch position is claimed, and a read or a no that a later request or answer overtook does not
 * replace what is shown (a late no only takes its own guess away). Every list of guesses that arrives also sets the number at the
 * navigation.
 * @param state - The last state, or null before it loaded
 * @param stateFailed - True when the state could not be read
 * @param guesses - The shown guesses
 * @param guessesFailed - True when the guesses could not be read
 * @param gone - True after an answer hit a guess that is not there any more
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable, tap } from 'rxjs';
import { GuessList } from '../../domain/models/memory/guess-list.interface';
import { LongTurnState } from '../../domain/models/memory/long-turn-state.interface';
import { MemoryGuess } from '../../domain/models/memory/memory-guess.interface';
import { LongTurnService } from './long-turn.service';
import { MemoryService } from './memory.service';

@Injectable()
export class LongTurnStore {
  private readonly service = inject(LongTurnService);
  private readonly memory = inject(MemoryService);
  private readonly destroyRef = inject(DestroyRef);
  private stateEpoch = 0;
  private listEpoch = 0;

  private readonly current = signal<LongTurnState | null>(null);
  private readonly listed = signal<readonly MemoryGuess[]>([]);
  readonly state = this.current.asReadonly();
  readonly guesses = this.listed.asReadonly();
  readonly stateFailed = signal(false);
  readonly guessesFailed = signal(false);
  readonly gone = signal(false);

  loadState(): void {
    const epoch = ++this.stateEpoch;
    this.service
      .state()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (state) => {
          if (epoch === this.stateEpoch) this.takeState(state);
        },
        error: () => {
          if (epoch !== this.stateEpoch) return;
          this.current.set(null);
          this.stateFailed.set(true);
        },
      });
  }

  loadGuesses(): void {
    const epoch = ++this.listEpoch;
    this.service
      .guesses()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (list) => {
          if (epoch === this.listEpoch) this.takeGuesses(list);
        },
        error: () => {
          if (epoch === this.listEpoch) this.guessesFailed.set(true);
        },
      });
  }

  switchTo(on: boolean): Observable<LongTurnState> {
    return this.service.switchTo(on).pipe(tap((state) => this.takeState(state)));
  }

  deleteAll(): Observable<LongTurnState> {
    return this.service.deleteAll().pipe(
      tap((state) => {
        this.takeState(state);
        this.takeGuesses({ guesses: [] });
      }),
    );
  }

  /** After the owner's yes or no: the guess leaves the list and the counts are read anew. */
  answered(guessId: string): void {
    this.gone.set(false);
    this.takeGuesses({ guesses: this.listed().filter((guess) => guess.id !== guessId) });
    this.loadState();
  }

  no(guessId: string): Observable<GuessList> {
    const epoch = ++this.listEpoch;
    return this.service.no(guessId).pipe(
      tap((list) => {
        if (epoch !== this.listEpoch) {
          this.answered(guessId);
          return;
        }

        this.gone.set(false);
        this.takeGuesses(list);
        this.loadState();
      }),
    );
  }

  missing(): void {
    this.gone.set(true);
    this.loadGuesses();
    this.loadState();
  }

  private takeState(state: LongTurnState): void {
    this.stateEpoch++;
    this.current.set(state);
    this.stateFailed.set(false);
  }

  private takeGuesses(list: GuessList): void {
    this.listEpoch++;
    this.listed.set(list.guesses);
    this.guessesFailed.set(false);
    this.memory.heardGuesses(list.guesses.length);
  }
}
