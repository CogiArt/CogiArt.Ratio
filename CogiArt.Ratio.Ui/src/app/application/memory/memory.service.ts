// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Application service of Ratio's memory, the HTTP calls of the memory routes: the overview, the owner's decision on a candidate (keep, keep with the owner's own text, reject),
 * changing, withdrawing and deleting an item (a change may carry the owner's kind and keywords), deleting a rejected candidate, and the answer to the question after a changed draft. Every change answers with the new overview. The
 * request guard header is added by the app's interceptor.
 * It also holds the number of suggestions that wait for the owner, for the memory's place in the navigation and the start page: the
 * waiting candidates plus the shown guesses and supposed habits. Every overview that passes here sets the candidates, every list of
 * guesses the guesses (heardGuesses()), every state of the habits the habits (heardHabits()), recountOpen() reads the numbers alone (a background request; a restricted session asks nothing; a failed or overtaken
 * read changes nothing) and forgetOpen() empties it when the session ends. recountOnLook() is the same read for the looks of a
 * surrounding frame, which come every few seconds: only when the last read is LOOK_RECOUNT_INTERVAL_MS old and none is on its way.
 * @param openSuggestions - The waiting candidates, shown guesses and shown habits as last heard, 0 before and without a session
 * @param shownGuesses - The shown guesses and habits alone
 * @param heard - The last overview that passed here, so a card knows an entry that was withdrawn since the card was read
 */
import { HttpClient } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { kcBackgroundContext, KcSessionRestrictionService } from '@cogiart/common/core';
import { finalize, MonoTypeOperatorFunction, Observable, switchMap, tap, throwError } from 'rxjs';
import { CANDIDATES_SEGMENT, DECISION_SEGMENT, ITEM_ACTIVE, ITEMS_SEGMENT, LOOK_RECOUNT_INTERVAL_MS, MEMORY_PATH, MemoryDecision, VECTORS_SEGMENT, WAITING_SEGMENT, WITHDRAW_SEGMENT } from '../../domain/constants/memory.constants';
import { CORRECTIONS_SEGMENT } from '../../domain/constants/correction.constants';
import { MemoryItemChangedError } from './memory-item-changed.error';
import { waitingSuggestions } from '../../domain/helpers/overview.helper';
import { CorrectionAnswer } from '../../domain/models/memory/correction-answer.interface';
import { MemoryChange } from '../../domain/models/memory/memory-change.interface';
import { MemoryOverview } from '../../domain/models/memory/memory-overview.interface';
import { MemorySearch } from '../../domain/models/memory/memory-search.interface';
import { MemoryWaitingCount } from '../../domain/models/memory/memory-waiting-count.interface';

@Injectable({ providedIn: 'root' })
export class MemoryService {
  private readonly http = inject(HttpClient);
  private readonly restriction = inject(KcSessionRestrictionService);
  private readonly open = signal(0);
  private readonly guesses = signal(0);
  private readonly habits = signal(0);
  private openEpoch = 0;
  private guessEpoch = 0;
  private habitEpoch = 0;
  private lastReadAt = 0;
  private readsOnTheWay = 0;
  private readonly latest = signal<MemoryOverview | null>(null);

  readonly shownGuesses = computed(() => this.guesses() + this.habits());
  readonly openSuggestions = computed(() => this.open() + this.shownGuesses());
  readonly heard = this.latest.asReadonly();

  recountOnLook(): void {
    if (this.readsOnTheWay > 0 || Date.now() - this.lastReadAt < LOOK_RECOUNT_INTERVAL_MS) return;
    this.recountOpen();
  }

  recountOpen(): void {
    if (this.restriction.restricted()) {
      this.forgetOpen();
      return;
    }

    const epoch = ++this.openEpoch;
    const guessEpoch = ++this.guessEpoch;
    const habitEpoch = ++this.habitEpoch;
    this.lastReadAt = Date.now();
    this.readsOnTheWay++;
    const read = this.http.get<MemoryWaitingCount>(`${MEMORY_PATH}/${WAITING_SEGMENT}`, { context: kcBackgroundContext(true) });
    read.pipe(finalize(() => this.readsOnTheWay--)).subscribe({
      next: ({ count, guesses = 0, habits = 0 }) => {
        if (epoch === this.openEpoch) this.open.set(count);
        if (guessEpoch === this.guessEpoch) this.guesses.set(guesses);
        if (habitEpoch === this.habitEpoch) this.habits.set(habits);
      },
      error: () => undefined,
    });
  }

  forgetOpen(): void {
    this.openEpoch++;
    this.open.set(0);
    this.latest.set(null);
    this.heardGuesses(0);
    this.heardHabits(0);
  }

  heardGuesses(shown: number): void {
    this.guessEpoch++;
    this.guesses.set(shown);
  }

  heardHabits(shown: number): void {
    this.habitEpoch++;
    this.habits.set(shown);
  }

  overview(): Observable<MemoryOverview> {
    const epoch = this.openEpoch;
    return this.http.get<MemoryOverview>(MEMORY_PATH).pipe(
      tap((overview) => {
        if (epoch === this.openEpoch) this.counted(overview);
      }),
    );
  }

  search(): Observable<MemorySearch> {
    return this.http.get<MemorySearch>(`${MEMORY_PATH}/${VECTORS_SEGMENT}`);
  }

  decide(candidateId: string, decision: MemoryDecision, text: string | null, change: MemoryChange | null = null): Observable<MemoryOverview> {
    return this.http.post<MemoryOverview>(`${MEMORY_PATH}/${CANDIDATES_SEGMENT}/${candidateId}/${DECISION_SEGMENT}`, { decision, text, ...change }).pipe(this.asCounted());
  }

  deleteCandidate(candidateId: string): Observable<MemoryOverview> {
    return this.http.delete<MemoryOverview>(`${MEMORY_PATH}/${CANDIDATES_SEGMENT}/${candidateId}`).pipe(this.asCounted());
  }

  changeItem(itemId: string, text: string, change: MemoryChange | null = null): Observable<MemoryOverview> {
    return this.http.put<MemoryOverview>(`${MEMORY_PATH}/${ITEMS_SEGMENT}/${itemId}`, { text, ...change }).pipe(this.asCounted());
  }

  /** Looks first, so that an entry changed in another window is not withdrawn unseen (MemoryItemChangedError). */
  withdrawItem(itemId: string, shownText: string): Observable<MemoryOverview> {
    return this.overview().pipe(
      switchMap((overview) =>
        overview.items.some((item) => item.id === itemId && item.status === ITEM_ACTIVE && item.text !== shownText)
          ? throwError(() => new MemoryItemChangedError(overview))
          : this.http.post<MemoryOverview>(`${MEMORY_PATH}/${ITEMS_SEGMENT}/${itemId}/${WITHDRAW_SEGMENT}`, {}).pipe(this.asCounted()),
      ),
    );
  }

  deleteItem(itemId: string): Observable<MemoryOverview> {
    return this.http.delete<MemoryOverview>(`${MEMORY_PATH}/${ITEMS_SEGMENT}/${itemId}`).pipe(this.asCounted());
  }

  answerCorrection(runId: string, answer: CorrectionAnswer): Observable<MemoryOverview> {
    return this.http.post<MemoryOverview>(`${MEMORY_PATH}/${CORRECTIONS_SEGMENT}/${runId}`, answer).pipe(this.asCounted());
  }

  /** Takes the number of waiting candidates from an overview another route answered with. */
  counted(overview: MemoryOverview): void {
    this.openEpoch++;
    this.open.set(waitingSuggestions(overview).length);
    this.latest.set(overview);
  }

  private asCounted(): MonoTypeOperatorFunction<MemoryOverview> {
    return tap((overview) => this.counted(overview));
  }
}
