// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A memory candidate as a card, used under a run and on the memory page: the kind, the English text Regista would store (or, for a
 * pasted command whose text was too long, the request to write it), always the owner's original sentence beside it, and the owner's
 * buttons Keep, Change (an editor whose text is stored exactly as written) and Reject; a rejected or expired candidate offers only Delete. The
 * card sends the decision itself and emits the new overview; a refusal shows its text on the card, and when the item a change proposal replaces changed meanwhile the proposal lapses on the server (Expired): the card says so, reads the overview again and emits it as reloaded, and the parent then drops it from its waiting cards (the memory page lists it as expired).
 * @param candidate - The candidate shown
 * @param changed - Emits the overview the server answered with after a decision
 * @param reloaded - Emits the freshly read overview after a refusal because the replaced item changed
 * @param onPage - True on the memory page, where a full memory is shown without the pointer to that page
 * @param refused - Emits after any other refusal (HTTP 409), so a card under a run can read its run's memory part again
 * @param lapsed - Emits when the decision was refused because the replaced item changed, so a run keeps the notice after the card is gone
 * @param started - Emits when a decision is sent, so a run can drop an earlier lapse notice
 * @param editing - True while the owner writes their own text
 * @param draft - The owner's text in the editor, counted against the limit of an item's text
 * @param busy - True while a decision is on its way
 * @param errorKey - The i18n key of the last refusal, or null
 * @param cardLabel - The accessible name of the card and part of the name of each of its buttons: the proposed text, or the owner's sentence when there is none
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { ACCEPT, CANDIDATE_EXPIRED, CANDIDATE_REJECTED, CHANGE, MEMORY_ERROR_FULL_ON_PAGE_KEY, MEMORY_ERROR_KEYS, MEMORY_ITEM_MAX_CHARS, MEMORY_KIND_KEYS, REJECT } from '../memory.constants';
import { MemoryCandidate } from '../memory-candidate.interface';
import { isRefusal, memoryErrorKey } from '../memory-error.helper';
import { MemoryOverview } from '../memory-overview.interface';
import { MemoryService } from '../memory.service';

@Component({
  selector: 'regista-memory-candidate-card',
  imports: [TranslateModule],
  templateUrl: './memory-candidate-card.component.html',
  styleUrl: './memory-candidate-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MemoryCandidateCardComponent {
  private readonly service = inject(MemoryService);
  private readonly destroyRef = inject(DestroyRef);

  readonly candidate = input.required<MemoryCandidate>();
  readonly onPage = input(false);
  readonly changed = output<MemoryOverview>();
  readonly reloaded = output<MemoryOverview>();
  readonly refused = output<void>();
  readonly lapsed = output<void>();
  readonly started = output<void>();
  readonly editing = signal(false);
  readonly draft = signal('');
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly maxChars = MEMORY_ITEM_MAX_CHARS;
  readonly rejected = computed(() => this.candidate().status === CANDIDATE_REJECTED || this.candidate().status === CANDIDATE_EXPIRED);
  readonly hasText = computed(() => this.candidate().proposedText.trim().length > 0);
  readonly kindKey = computed(() => MEMORY_KIND_KEYS[this.candidate().kind]);
  readonly cardLabel = computed(() => this.candidate().proposedText.trim() || this.candidate().originQuote);

  accept(): void {
    this.send(this.service.decide(this.candidate().id, ACCEPT, null));
  }

  startEdit(): void {
    this.draft.set(this.candidate().proposedText);
    this.errorKey.set(null);
    this.editing.set(true);
  }

  cancelEdit(): void {
    this.editing.set(false);
  }

  onDraft(event: Event): void {
    this.draft.set((event.target as HTMLTextAreaElement).value);
  }

  save(): void {
    this.send(this.service.decide(this.candidate().id, CHANGE, this.draft()));
  }

  reject(): void {
    this.send(this.service.decide(this.candidate().id, REJECT, null));
  }

  remove(): void {
    this.send(this.service.deleteCandidate(this.candidate().id));
  }

  private send(request: Observable<MemoryOverview>): void {
    this.started.emit();
    this.busy.set(true);
    this.errorKey.set(null);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (overview) => {
        this.busy.set(false);
        this.editing.set(false);
        this.changed.emit(overview);
      },
      error: (error: unknown) => {
        this.busy.set(false);
        const key = this.errorKeyOf(error);
        this.errorKey.set(key);
        if (key === MEMORY_ERROR_KEYS.ReplacedItemChanged) {
          this.lapsed.emit();
          this.reload();
        } else if (isRefusal(error)) {
          this.refused.emit();
        }
      },
    });
  }

  private errorKeyOf(error: unknown): string {
    const key = memoryErrorKey(error);
    return key === MEMORY_ERROR_KEYS.MemoryFull && this.onPage() ? MEMORY_ERROR_FULL_ON_PAGE_KEY : key;
  }

  private reload(): void {
    this.service
      .overview()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: (overview) => this.reloaded.emit(overview) });
  }
}
