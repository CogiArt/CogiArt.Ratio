// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The memory page: what Ratio remembers at the owner's wish. It loads the overview and shows the waiting proposals, the items that
 * apply now, and, collapsed, the withdrawn items and the rejected proposals (with the expired ones under their own heading, each deletable), each as a card with the stored (English) text and the owner's original
 * sentence beside it, plus the counts (proposed, kept, rejected, expired) and the share of kept proposals (kept divided by proposed, the
 * measure of success; none while nothing was proposed), below it the same share per kind (from the counts per kind; a kind without proposals says so; none of these lines while the whole memory has no proposals). Every card sends its change itself; the page takes the
 * overview the card answered with. The first load ends with the page. Inside the client shell, which hides header and navigation,
 * the page links back to the settings.
 * @param overview - The last overview, or null before it loaded
 * @param keptShare - Kept divided by proposed in whole percent, or null while nothing was proposed
 * @param keptShareByKind - For each kind its label key and kept share in whole percent, or null while nothing of that kind was proposed
 * @param errorKey - The i18n key of a failed load, or null
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { KcShellHostService } from '@cogiart/common/core';
import { TranslateModule } from '@ngx-translate/core';
import { SETTINGS_URL } from '../../../domain/constants/app-paths.constants';
import { MemoryCandidateCardComponent } from './memory-candidate-card/memory-candidate-card.component';
import { MemoryItemCardComponent } from './memory-item-card/memory-item-card.component';
import { CANDIDATE_REJECTED, CANDIDATE_WAITING, ITEM_ACTIVE, ITEM_WITHDRAWN, MEMORY_KIND_KEYS, PERCENT } from '../../../domain/constants/memory.constants';
import { memoryErrorKey } from '../../../application/memory/memory-error.helper';
import { MemoryOverview } from '../../../domain/models/memory/memory-overview.interface';
import { MemoryService } from '../../../application/memory/memory.service';

@Component({
  selector: 'ratio-memory-page',
  imports: [TranslateModule, RouterLink, MemoryCandidateCardComponent, MemoryItemCardComponent],
  templateUrl: './memory-page.component.html',
  styleUrl: './memory-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MemoryPageComponent implements OnInit {
  private readonly service = inject(MemoryService);
  private readonly destroyRef = inject(DestroyRef);

  readonly hosted = inject(KcShellHostService).isHosted;
  readonly settingsUrl = SETTINGS_URL;

  readonly overview = signal<MemoryOverview | null>(null);
  readonly errorKey = signal<string | null>(null);
  readonly waiting = computed(() => this.overview()?.candidates.filter((candidate) => candidate.status === CANDIDATE_WAITING) ?? []);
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
    this.service
      .overview()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (overview) => this.overview.set(overview),
        error: (error: unknown) => this.errorKey.set(memoryErrorKey(error)),
      });
  }

  take(overview: MemoryOverview): void {
    this.overview.set(overview);
  }
}
