// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The memory page: what Ratio remembers at the owner's wish. It loads the overview and shows the waiting proposals, the items that
 * apply now, and, collapsed, the withdrawn items and the rejected proposals (with the expired ones under their own heading, each deletable), each as a card with the stored (English) text and the owner's original
 * sentence beside it, plus the counts (proposed, kept, rejected, expired) and the share of kept proposals (kept divided by proposed, the
 * measure of success; none while nothing was proposed), below it the same share per kind (from the counts per kind; a kind without proposals says so; none of these lines while the whole memory has no proposals). Every card sends its change itself; the page takes the
 * overview the card answered with. The first load ends with the page.
 * Opened with the query parameter from (a conversation) it shows only that conversation's waiting candidates and a way to show everything again; the share of kept proposals also stands per dose of a conversation.
 * Above the proposals stand the guesses of the weekly reading (<ratio-memory-guesses>) and the supposed habits (<ratio-memory-habits>), below the lists
 * their switches (<ratio-weekly-reading>, <ratio-habit-reading>) and the card of the daily search for promises
 * (<ratio-promise-reading>); all only on the whole page.
 * At its end stands the record of actions (<ratio-action-record>), whatever the overview's state.
 * @param overview - The last overview, or null before it loaded
 * @param keywordsOnly - True while the search by meaning cannot be used; a quiet line says that keywords are used for now
 * @param keptShare - Kept divided by proposed in whole percent, or null while nothing was proposed
 * @param keptShareByKind - For each kind its label key and kept share in whole percent, or null while nothing of that kind was proposed
 * @param from - The conversation whose waiting candidates alone are shown, or none for the whole page
 * @param errorKey - The i18n key of a failed load, or null
 * @param saved - What the line says about the proposal kept last (its text, or the owner's sentence), or the newest item after a yes to a guess or a habit (the overview lists items oldest first), so
 * the page shows what is remembered now; null before
 * @param withdrawnOpen - Whether the withdrawn items are unfolded (closed when the page opens)
 * @param rejectedOpen - Whether the rejected and expired proposals are unfolded (closed when the page opens)
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { KcPageTitleComponent, KcSectionHeaderComponent } from '@cogiart/common/frame';
import { TranslateModule } from '@ngx-translate/core';
import { ActionRecordComponent } from './action-record/action-record.component';
import { MemoryCandidateCardComponent } from './memory-candidate-card/memory-candidate-card.component';
import { HabitReadingComponent } from './habit-reading/habit-reading.component';
import { MemoryGuessesComponent } from './memory-guesses/memory-guesses.component';
import { MemoryHabitsComponent } from './memory-habits/memory-habits.component';
import { MemoryItemCardComponent } from './memory-item-card/memory-item-card.component';
import { PromiseReadingComponent } from './promise-reading/promise-reading.component';
import { WeeklyReadingComponent } from './weekly-reading/weekly-reading.component';
import { HabitStore } from '../../../application/memory/habit.store';
import { LongTurnStore } from '../../../application/memory/long-turn.store';
import { CANDIDATE_REJECTED, CANDIDATE_WAITING, ITEM_ACTIVE, ITEM_WITHDRAWN, MEMORY_KIND_KEYS, PERCENT, VECTORS_READY } from '../../../domain/constants/memory.constants';
import { MEMORY_URL } from '../../../domain/constants/app-paths.constants';
import { memoryErrorKey } from '../../../application/memory/memory-error.helper';
import { KeptLine } from '../../../domain/models/memory/kept-line.interface';
import { MemoryOverview } from '../../../domain/models/memory/memory-overview.interface';
import { MemoryService } from '../../../application/memory/memory.service';

@Component({
  selector: 'ratio-memory-page',
  imports: [TranslateModule, RouterLink, KcPageTitleComponent, KcSectionHeaderComponent, MemoryCandidateCardComponent, MemoryItemCardComponent, ActionRecordComponent, MemoryGuessesComponent, MemoryHabitsComponent, WeeklyReadingComponent, HabitReadingComponent, PromiseReadingComponent],
  providers: [LongTurnStore, HabitStore],
  templateUrl: './memory-page.component.html',
  styleUrl: './memory-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MemoryPageComponent implements OnInit {
  private readonly service = inject(MemoryService);
  private readonly destroyRef = inject(DestroyRef);

  private overviewEpoch = 0;

  readonly from = input<string | undefined>(undefined);
  readonly memoryUrl = MEMORY_URL;
  readonly overview = signal<MemoryOverview | null>(null);
  readonly errorKey = signal<string | null>(null);
  readonly keywordsOnly = signal(false);
  readonly saved = signal<KeptLine | null>(null);
  readonly withdrawnOpen = signal(false);
  readonly rejectedOpen = signal(false);
  readonly waiting = computed(() => this.overview()?.candidates.filter((candidate) => candidate.status === CANDIDATE_WAITING) ?? []);
  readonly ofConversation = computed(() => this.waiting().filter((candidate) => candidate.conversationId === this.from()));
  readonly keptShareByDose = computed(() =>
    (this.overview()?.countsByDose ?? []).map((counts) => ({
      dose: counts.dose,
      labelKey: counts.max === null ? 'ratio.memory.page.dose-from' : 'ratio.memory.page.dose-range',
      bounds: { min: counts.min, max: counts.max },
      percent: counts.proposed > 0 ? Math.round((counts.kept / counts.proposed) * PERCENT) : null,
    })),
  );
  readonly rejected = computed(() => this.overview()?.candidates.filter((candidate) => candidate.status === CANDIDATE_REJECTED) ?? []);
  readonly expired = computed(() => this.overview()?.expired ?? []);
  readonly active = computed(() => this.overview()?.items.filter((item) => item.status === ITEM_ACTIVE) ?? []);
  readonly withdrawn = computed(() => this.overview()?.items.filter((item) => item.status === ITEM_WITHDRAWN) ?? []);
  readonly keptShare = computed(() => {
    const counts = this.overview()?.counts;
    return counts && counts.proposed > 0 ? Math.round((counts.kept / counts.proposed) * PERCENT) : null;
  });
  readonly keptShareByKind = computed(() =>
    (this.overview()?.countsByKind ?? []).map((counts) => ({
      kind: counts.kind,
      kindKey: MEMORY_KIND_KEYS[counts.kind],
      percent: counts.proposed > 0 ? Math.round((counts.kept / counts.proposed) * PERCENT) : null,
    })),
  );
  readonly empty = computed(() => this.waiting().length + this.rejected().length + this.expired().length + this.active().length + this.withdrawn().length === 0);

  ngOnInit(): void {
    this.loadOverview();
    this.service
      .search()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (search) => this.keywordsOnly.set(search.state !== VECTORS_READY || !search.modelAvailable),
        // Without an answer nothing is claimed about the search.
        error: () => this.keywordsOnly.set(false),
      });
  }

  loadOverview(): void {
    const epoch = ++this.overviewEpoch;
    this.service
      .overview()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (overview) => {
          if (epoch === this.overviewEpoch) this.take(overview);
        },
        error: (error: unknown) => {
          if (epoch === this.overviewEpoch) this.errorKey.set(memoryErrorKey(error));
        },
      });
  }

  take(overview: MemoryOverview): void {
    this.overviewEpoch++;
    this.errorKey.set(null);
    this.overview.set(overview);
  }

  takeKept(overview: MemoryOverview): void {
    const text = overview.items.at(-1)?.text;
    this.saved.set(text === undefined ? null : { text, fromSentence: false });
    this.take(overview);
  }
}
