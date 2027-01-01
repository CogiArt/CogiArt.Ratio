// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A stored memory item as a card, used under a run (items stored by the owner's command) and on the memory page: the kind, the stored
 * text, always the owner's original sentence beside it (a fact about the owner, stored in the owner's language, leads with the
 * stored text and folds the sentence in; its editor shows the sentence again), since when it applies; an active item offers Change (an
 * editor whose text is stored exactly as written; it takes the focus, Escape or Cancel closes it and gives the focus back to Change) and Withdraw (labelled Undo under a run), a withdrawn item offers Delete. The card
 * sends the change itself and emits the new overview; a refusal shows its text on the card.
 * @param item - The item shown
 * @param undo - True under a run, where withdrawing is the undo of a direct command
 * @param onPage - True on the memory page, where a full memory is shown without the pointer to that page
 * @param changed - Emits the overview the server answered with after a change
 * @param refused - Emits after a refusal (HTTP 409), so a card under a run can read its run's memory part again
 * @param started - Emits when a change is sent, so a run can drop an earlier lapse notice
 * @param editing - True while the owner writes a new text
 * @param edited - True while the editor holds something that is not saved: on the memory page it is reported as unsaved input, under a run only as lost by a reload, because the main page stays when another page opens
 * @param draft - The owner's text in the editor, counted against the limit of an item's text
 * @param kindDraft - The kind chosen in the editor (preference, rule, project or decision)
 * @param keywordsDraft - The keyword field of the editor (comma or line separated); it is shown, and required, only for a project or decision
 * @param keywordsProblem - The i18n key of the keyword limit the draft breaks (more than eight, or a keyword that is too short, too long or without a letter or digit), or null
 * @param keywordsRefused - True when the last refusal was KeywordsInvalid
 * @param keywordsInvalid - True while the keyword field breaks a limit or the server refused its keywords (shown to assistive technology as invalid)
 * @param canSave - True when the text is not empty and an anchored kind has one to eight valid keywords
 * @param busy - True while a change is on its way
 * @param errorKey - The i18n key of the last refusal, or null
 * @param cardLabel - The accessible name of the card and part of the name of each of its buttons (built in the template): the stored text of a fact about the owner; else on the memory page the stored text, marked as the version for the model, and under a run the owner's sentence
 */
import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, Injector, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { KcIconBookOpenComponent, KcNoteCardComponent } from '@cogiart/common/frame';
import { TranslateModule } from '@ngx-translate/core';
import { KcRefuseHeldKeyDirective, kcReportUnsavedInput } from '@cogiart/common/core';
import { Observable } from 'rxjs';
import { ITEM_ACTIVE, MEMORY_ERROR_KEYS, MEMORY_ITEM_MAX_CHARS, MEMORY_KIND_KEYS, MEMORY_KINDS, ORIGIN_PASTED, OWNER_FACT_KEY, MemoryKind, RUN_CARD_ID_PREFIX } from '../../../../domain/constants/memory.constants';
import { OpeningHoldService } from '../../../../application/conversations/opening-hold.service';
import { reportLostByReload } from '../../../../application/shell/reload-on-chunk-error.helper';
import { isRefusal, memoryCardErrorKey } from '../../../../application/memory/memory-error.helper';
import { MemoryItemChangedError } from '../../../../application/memory/memory-item-changed.error';
import { isAnchoredKind, joinKeywords, keywordsProblemKey, splitKeywords } from '../../../../domain/helpers/memory-keywords.helper';
import { MemoryItem } from '../../../../domain/models/memory/memory-item.interface';
import { MemoryOverview } from '../../../../domain/models/memory/memory-overview.interface';
import { MemoryService } from '../../../../application/memory/memory.service';
import { PASTED, RequestSegmentKind } from '../../../../domain/constants/run.constants';
import { TypedEditTracker } from '../../../../domain/helpers/typed-edit-tracker';
import { TYPED_EDIT_KIND } from '../../../../domain/helpers/typed-edit.helper';
import { refuseHeldEnter } from '../../../shared/held-key.helper';
import { uiLanguage } from '../../../shared/ui-language.helper';
import { formatSourceDate } from '../../../../domain/helpers/source-date.helper';
import { focusAfterRender } from '../focus-after-render.helper';
import { goesAlongKey } from '../goes-along.helper';

@Component({
  selector: 'ratio-memory-item-card',
  imports: [NgTemplateOutlet, KcNoteCardComponent, KcIconBookOpenComponent, TranslateModule, KcRefuseHeldKeyDirective],
  templateUrl: './memory-item-card.component.html',
  styleUrl: './memory-item-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(keydown.escape)': 'onEscape($event)' },
})
export class MemoryItemCardComponent {
  private readonly service = inject(MemoryService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly host: ElementRef<HTMLElement> = inject(ElementRef);
  private readonly injector = inject(Injector);
  readonly openingHeld = inject(OpeningHoldService).held;

  readonly item = input.required<MemoryItem>();
  readonly undo = input(false);
  readonly onPage = input(false);
  /** The page and a run under it can show the same entry at once, so their element ids differ. */
  readonly cardId = computed(() => (this.onPage() ? '' : RUN_CARD_ID_PREFIX) + this.item().id);
  readonly changed = output<MemoryOverview>();
  readonly refused = output<void>();
  readonly started = output<void>();
  readonly editing = signal(false);
  readonly draft = signal('');
  private readonly draftKind = signal<RequestSegmentKind>(TYPED_EDIT_KIND);
  readonly edits = new TypedEditTracker();
  readonly kindDraft = signal<MemoryKind>('Preference');
  readonly keywordsDraft = signal('');
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly maxChars = MEMORY_ITEM_MAX_CHARS;
  readonly refuseHeldEnter = refuseHeldEnter;
  readonly kinds = MEMORY_KINDS;
  readonly kindKeys = MEMORY_KIND_KEYS;
  private readonly language = uiLanguage();
  readonly active = computed(() => this.item().status === ITEM_ACTIVE);
  readonly pasted = computed(() => this.item().origin === ORIGIN_PASTED);
  readonly goesAlongKey = computed(() => goesAlongKey([this.item().kind]));
  readonly kindKey = computed(() => (this.item().isFact ? OWNER_FACT_KEY : MEMORY_KIND_KEYS[this.item().kind]));
  readonly keywordLine = computed(() => joinKeywords(this.item().keywords));
  readonly anchoredDraft = computed(() => isAnchoredKind(this.kindDraft()));
  readonly keywordsProblem = computed(() => (this.anchoredDraft() ? keywordsProblemKey(splitKeywords(this.keywordsDraft())) : null));
  readonly keywordsRefused = computed(() => this.errorKey() === MEMORY_ERROR_KEYS.KeywordsInvalid);
  readonly keywordsInvalid = computed(() => this.keywordsProblem() !== null || this.keywordsRefused());
  readonly canSave = computed(
    () => this.draft().trim().length > 0 && (!this.anchoredDraft() || (splitKeywords(this.keywordsDraft()).length > 0 && this.keywordsProblem() === null)),
  );
  readonly edited = computed(
    () =>
      this.editing() &&
      (this.draft() !== this.item().text || this.kindDraft() !== this.item().kind || this.keywordsDraft() !== joinKeywords(this.item().keywords)),
  );

  constructor() {
    kcReportUnsavedInput({ input: () => this.onPage() && this.edited() });
    reportLostByReload(() => !this.onPage() && this.edited());
  }

  startEdit(): void {
    this.draft.set(this.item().text);
    this.kindDraft.set(this.item().kind);
    this.keywordsDraft.set(joinKeywords(this.item().keywords));
    this.draftKind.set(TYPED_EDIT_KIND);
    this.edits.reset();
    this.errorKey.set(null);
    this.editing.set(true);
  }

  openEdit(): void {
    this.startEdit();
    focusAfterRender(this.host.nativeElement, this.injector, '.ratio-memory-edit');
  }

  closeEdit(): void {
    this.cancelEdit();
    focusAfterRender(this.host.nativeElement, this.injector, '.ratio-memory-change');
  }

  onEscape(event: Event): void {
    if (!this.editing() || this.busy() || (event as KeyboardEvent).isComposing) return;
    event.preventDefault();
    event.stopPropagation();
    this.closeEdit();
  }

  cancelEdit(): void {
    this.editing.set(false);
  }

  onDraft(event: Event): void {
    const previous = this.draft();
    const next = (event.target as HTMLTextAreaElement).value;
    this.draft.set(next);
    if (!this.edits.isTyped(event, previous, next)) {
      this.draftKind.set(PASTED);
    }
  }

  onKind(event: Event): void {
    this.kindDraft.set((event.target as HTMLSelectElement).value as MemoryKind);
  }

  onKeywords(event: Event): void {
    this.keywordsDraft.set((event.target as HTMLTextAreaElement).value);
  }

  save(): void {
    const keywords = this.anchoredDraft() ? { keywords: splitKeywords(this.keywordsDraft()) } : {};
    this.send(this.service.changeItem(this.item().id, this.draft(), { kind: this.kindDraft(), textKind: this.draftKind(), ...keywords }));
  }

  withdraw(): void {
    this.send(this.service.withdrawItem(this.item().id, this.item().text));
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
        this.errorKey.set(memoryCardErrorKey(error, this.onPage()));
        if (error instanceof MemoryItemChangedError) {
          this.changed.emit(error.overview);
        }
        if (isRefusal(error)) {
          this.refused.emit();
        }
      },
    });
  }

  dateOf(value: string): string {
    return formatSourceDate(value, this.language());
  }
}
