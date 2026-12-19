// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A stored memory item as a card, used under a run (items stored by the owner's command) and on the memory page: the kind, the stored
 * text, always the owner's original sentence beside it, since when it applies and when to review it; an active item offers Change (an
 * editor whose text is stored exactly as written) and Withdraw (labelled Undo under a run), a withdrawn item offers Delete. The card
 * sends the change itself and emits the new overview; a refusal shows its text on the card.
 * @param item - The item shown
 * @param undo - True under a run, where withdrawing is the undo of a direct command
 * @param changed - Emits the overview the server answered with after a change
 * @param refused - Emits after a refusal (HTTP 409), so a card under a run can read its run's memory part again
 * @param started - Emits when a change is sent, so a run can drop an earlier lapse notice
 * @param editing - True while the owner writes a new text
 * @param draft - The owner's text in the editor, counted against the limit of an item's text
 * @param busy - True while a change is on its way
 * @param errorKey - The i18n key of the last refusal, or null
 * @param cardLabel - The accessible name of the card and part of the name of each of its buttons: the stored text
 */
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { ITEM_ACTIVE, MEMORY_DATE_FORMAT, MEMORY_ITEM_MAX_CHARS, MEMORY_KIND_KEYS } from '../memory.constants';
import { isRefusal, memoryErrorKey } from '../memory-error.helper';
import { MemoryItem } from '../memory-item.interface';
import { MemoryOverview } from '../memory-overview.interface';
import { MemoryService } from '../memory.service';

@Component({
  selector: 'regista-memory-item-card',
  imports: [TranslateModule, DatePipe],
  templateUrl: './memory-item-card.component.html',
  styleUrl: './memory-item-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MemoryItemCardComponent {
  private readonly service = inject(MemoryService);
  private readonly destroyRef = inject(DestroyRef);

  readonly item = input.required<MemoryItem>();
  readonly undo = input(false);
  readonly changed = output<MemoryOverview>();
  readonly refused = output<void>();
  readonly started = output<void>();
  readonly editing = signal(false);
  readonly draft = signal('');
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly maxChars = MEMORY_ITEM_MAX_CHARS;
  readonly dateFormat = MEMORY_DATE_FORMAT;
  readonly active = computed(() => this.item().status === ITEM_ACTIVE);
  readonly kindKey = computed(() => MEMORY_KIND_KEYS[this.item().kind]);
  readonly cardLabel = computed(() => this.item().text);

  startEdit(): void {
    this.draft.set(this.item().text);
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
    this.send(this.service.changeItem(this.item().id, this.draft()));
  }

  withdraw(): void {
    this.send(this.service.withdrawItem(this.item().id));
  }

  remove(): void {
    this.send(this.service.deleteItem(this.item().id));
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
        this.errorKey.set(memoryErrorKey(error));
        if (isRefusal(error)) {
          this.refused.emit();
        }
      },
    });
  }
}
