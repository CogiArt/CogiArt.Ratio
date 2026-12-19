// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The memory page: what Regista remembers at the owner's wish. It loads the overview and shows the waiting proposals, the items that
 * apply now, and, collapsed, the withdrawn items and the rejected proposals, each as a card with the stored (English) text and the owner's original
 * sentence beside it, plus the counts (proposed, kept, rejected, expired). Every card sends its change itself; the page takes the
 * overview the card answered with.
 * @param overview - The last overview, or null before it loaded
 * @param errorKey - The i18n key of a failed load, or null
 */
import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { MemoryCandidateCardComponent } from '../memory/memory-candidate-card/memory-candidate-card.component';
import { MemoryItemCardComponent } from '../memory/memory-item-card/memory-item-card.component';
import { CANDIDATE_REJECTED, CANDIDATE_WAITING, ITEM_ACTIVE, ITEM_WITHDRAWN } from '../memory/memory.constants';
import { memoryErrorKey } from '../memory/memory-error.helper';
import { MemoryOverview } from '../memory/memory-overview.interface';
import { MemoryService } from '../memory/memory.service';

@Component({
  selector: 'regista-memory-page',
  imports: [TranslateModule, MemoryCandidateCardComponent, MemoryItemCardComponent],
  templateUrl: './memory-page.component.html',
  styleUrl: './memory-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MemoryPageComponent implements OnInit {
  private readonly service = inject(MemoryService);

  readonly overview = signal<MemoryOverview | null>(null);
  readonly errorKey = signal<string | null>(null);
  readonly waiting = computed(() => this.overview()?.candidates.filter((candidate) => candidate.status === CANDIDATE_WAITING) ?? []);
  readonly rejected = computed(() => this.overview()?.candidates.filter((candidate) => candidate.status === CANDIDATE_REJECTED) ?? []);
  readonly active = computed(() => this.overview()?.items.filter((item) => item.status === ITEM_ACTIVE) ?? []);
  readonly withdrawn = computed(() => this.overview()?.items.filter((item) => item.status === ITEM_WITHDRAWN) ?? []);
  readonly empty = computed(() => this.waiting().length + this.rejected().length + this.active().length + this.withdrawn().length === 0);

  ngOnInit(): void {
    this.service.overview().subscribe({
      next: (overview) => this.overview.set(overview),
      error: (error: unknown) => this.errorKey.set(memoryErrorKey(error)),
    });
  }

  take(overview: MemoryOverview): void {
    this.overview.set(overview);
  }
}
