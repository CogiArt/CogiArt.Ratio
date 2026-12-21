// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The memory part under one run: while the pass runs a short note; nothing noted, the memory full (a command was not saved), a command that could not be noted (also when something else was noted) or the
 * memory not available as notices; the items stored by the owner's command in this run (Undo and Change, with a hint when one may contradict an item that stays active); the candidates offered
 * under the run (Keep, Change, Reject; a decided card leaves); and, folded, the items that applied to this answer, each with its kind and, for a project or decision chosen by keywords, the keywords that chose it, with notices when more matched than fit and when pasted text named known ones. Decided cards and
 * undone items are kept here, so the run view needs no new read; a card whose replaced item changed meanwhile is refreshed from the
 * overview the card reads again.
 * @param memory - The run's memory part from the run API
 * @param offered - The offered candidates still undecided
 * @param stored - The items stored by command, as the last overview showed them
 * @param refresh - Emits when a card was refused (HTTP 409), so the page reads this run's memory part again
 * @param lapsedNotice - True while the notice stays that a change card lapsed because its item changed; the page owns it per run
 * @param lapse - Emits when a card lapsed because its replaced item changed
 * @param activity - Emits when the owner starts any action on a card or item of this run
 */
import { ChangeDetectionStrategy, Component, computed, input, linkedSignal, output } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { MemoryCandidateCardComponent } from '../../memory/memory-candidate-card/memory-candidate-card.component';
import { MemoryItemCardComponent } from '../../memory/memory-item-card/memory-item-card.component';
import { MEMORY_KIND_KEYS, MEMORY_LATE, MEMORY_NOT_NOTED, MEMORY_PENDING, MEMORY_UNAVAILABLE } from '../../../../domain/constants/memory.constants';
import { MemoryContradiction } from '../../../../domain/models/memory/memory-contradiction.interface';
import { joinKeywords } from '../../../../domain/helpers/memory-keywords.helper';
import { MemoryOverview } from '../../../../domain/models/memory/memory-overview.interface';
import { RunMemory } from '../../../../domain/models/memory/run-memory.interface';

@Component({
  selector: 'ratio-run-memory',
  imports: [TranslateModule, MemoryCandidateCardComponent, MemoryItemCardComponent],
  templateUrl: './run-memory.component.html',
  styleUrl: './run-memory.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RunMemoryComponent {
  readonly memory = input.required<RunMemory>();
  readonly lapsedNotice = input(false);
  readonly refresh = output<void>();
  readonly lapse = output<void>();
  readonly activity = output<void>();
  readonly offered = linkedSignal(() => this.memory().offered);
  readonly stored = linkedSignal(() => this.memory().stored);
  readonly kindKeys = MEMORY_KIND_KEYS;
  readonly pending = computed(() => this.memory().state === MEMORY_PENDING);
  readonly notNoted = computed(() => this.memory().state === MEMORY_NOT_NOTED);
  readonly unavailable = computed(() => this.memory().state === MEMORY_UNAVAILABLE);
  readonly late = computed(() => this.memory().state === MEMORY_LATE);

  keywordLine(keywords: readonly string[]): string {
    return joinKeywords(keywords);
  }

  contradiction(itemId: string): MemoryContradiction | undefined {
    return this.memory().mayContradict.find((entry) => entry.storedItemId === itemId);
  }

  dropCandidate(candidateId: string): void {
    this.offered.update((candidates) => candidates.filter((candidate) => candidate.id !== candidateId));
  }

  refreshOffered(overview: MemoryOverview): void {
    this.offered.update((candidates) =>
      candidates.flatMap((candidate) => {
        const fresh = overview.candidates.find((entry) => entry.id === candidate.id);
        return fresh ? [fresh] : [];
      }),
    );
  }

  refreshStored(overview: MemoryOverview): void {
    this.stored.update((items) =>
      items.flatMap((item) => {
        const fresh = overview.items.find((candidate) => candidate.id === item.id);
        return fresh ? [fresh] : [];
      }),
    );
  }
}
