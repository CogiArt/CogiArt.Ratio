// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A memory candidate as a card. Under a run it shows only the owner's sentence with the buttons yes and no (a pasted command also its
 * pasted text; Change only when the entry cannot be kept as it is) and says that it can go to the AI provider, for a project or decision that the owner's sentence goes too. On the memory page it shows the kind, the English text for the model, folded (or, for a
 * pasted command whose text was too long, the request to write it), always the owner's original sentence beside it (a fact about the owner, stored in the owner's language,
 * leads with its text and folds the sentence in; its editor shows the sentence again), and the owner's
 * buttons Keep, Change (an editor whose text is stored exactly as written; opened by the button it takes the focus, Escape or Cancel closes it and gives the focus back to Change) and Reject; a rejected or expired candidate offers only Delete. A waiting card that names an earlier entry which is still there shows that entry and asks one question, whether only the new one holds (under a run with the earlier sentence), and offers only the new one (the earlier one is withdrawn), keep both, and not the new one; its editor offers the first two in place of Save. When the named entry is gone, the card does not ask and whatever keeps the new one withdraws nothing. The
 * card sends the decision itself and emits the new overview; a refusal shows its text on the card, and when the item a change proposal replaces changed meanwhile the proposal lapses on the server (Expired): the card says so, reads the overview again and emits it as reloaded, and the parent then drops it from its waiting cards (the memory page lists it as expired).
 * @param candidate - The candidate shown
 * @param alongside - Under a run: further candidates of the same sentence; the card shows what each fact among them is remembered as, and one yes or no goes for all that is still open
 * @param changed - Emits the overview the server answered with after a decision
 * @param kept - Emits, the moment the server has taken it (Keep or the owner's own text), what the page may say: a fact's, a pasted command's or an edited text as stored; else the owner's sentence, never the English text; also when a later part of the sentence then fails
 * @param declined - Emits before changed when the owner said no
 * @param reloaded - Emits the freshly read overview after a refusal because the replaced item changed
 * @param onPage - True on the memory page, where a full memory is shown without the pointer to that page and a waiting proposal from a
 * heard sentence says so by its quote
 * @param earlier - The entry the card asks about, as last heard: null without one, when it is gone, and on a rejected or expired card
 * @param asks - True when there is such an entry
 * @param refused - Emits after any other refusal (HTTP 409), so a card under a run can read its run's memory part again
 * @param lapsed - Emits when the decision was refused because the replaced item changed, so a run keeps the notice after the card is gone
 * @param started - Emits when a decision is sent, so a run can drop an earlier lapse notice
 * @param editing - True while the owner writes their own text
 * @param edited - True while the editor holds something that is not saved: on the memory page it is reported as unsaved input, under a run only as lost by a reload, because the main page stays when another page opens
 * @param draft - The owner's text in the editor, counted against the limit of an item's text
 * @param kindDraft - The kind chosen in the editor (preference, rule, project or decision)
 * @param keywordsDraft - The keyword field of the editor (comma or line separated); it is shown, and required, only for a project or decision
 * @param saidOn - The day the owner said the sentence, shown on the page, where a card can wait for weeks
 * @param needsKeywords - True for a project or decision without keywords: Keep would be refused, so the owner writes keywords first; a pasted command's card opens its editor at once
 * @param keywordsProblem - The i18n key of the keyword limit the draft breaks (more than eight, or a keyword that is too short, too long or without a letter or digit), or null
 * @param keywordsRefused - True when the last refusal was KeywordsInvalid
 * @param keywordsInvalid - True while the keyword field breaks a limit or the server refused its keywords (shown to assistive technology as invalid)
 * @param canSave - True when the text is not empty and an anchored kind has one to eight valid keywords
 * @param busy - True while a decision is on its way
 * @param errorKey - The i18n key of the last refusal, or null
 * @param cardLabel - The accessible name of the card and part of the name of each of its buttons (built in the template): on the memory page the proposed text (marked as the version for the model unless it is a fact about the owner), else the owner's sentence
 */
import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, Injector, input, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { KcIconBookOpenComponent, KcNoteCardComponent } from '@cogiart/common/frame';
import { TranslateModule } from '@ngx-translate/core';
import { KcRefuseHeldKeyDirective, kcReportUnsavedInput } from '@cogiart/common/core';
import { concat, last, Observable, tap } from 'rxjs';
import { HEARD_SEGMENT_MARK } from '../../../../domain/constants/heard.constants';
import { ACCEPT, CANDIDATE_EXPIRED, CANDIDATE_REJECTED, CANDIDATE_WAITING, CHANGE, ITEM_ACTIVE, MEMORY_ERROR_KEYS, MEMORY_ITEM_MAX_CHARS, MEMORY_KIND_KEYS, MEMORY_KINDS, OWNER_FACT_KEY, MemoryKind, ORIGIN_PASTED, REJECT, MemoryDecision, RUN_CARD_ID_PREFIX } from '../../../../domain/constants/memory.constants';
import { MemoryChange } from '../../../../domain/models/memory/memory-change.interface';
import { KeptLine } from '../../../../domain/models/memory/kept-line.interface';
import { MemoryCandidate } from '../../../../domain/models/memory/memory-candidate.interface';
import { OpeningHoldService } from '../../../../application/conversations/opening-hold.service';
import { reportLostByReload } from '../../../../application/shell/reload-on-chunk-error.helper';
import { isRefusal, memoryCardErrorKey } from '../../../../application/memory/memory-error.helper';
import { isAnchoredKind, joinKeywords, keywordsProblemKey, splitKeywords } from '../../../../domain/helpers/memory-keywords.helper';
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
  selector: 'ratio-memory-candidate-card',
  imports: [NgTemplateOutlet, KcNoteCardComponent, KcIconBookOpenComponent, TranslateModule, KcRefuseHeldKeyDirective],
  templateUrl: './memory-candidate-card.component.html',
  styleUrl: './memory-candidate-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(keydown.escape)': 'onEscape($event)' },
})
export class MemoryCandidateCardComponent implements OnInit {
  private readonly service = inject(MemoryService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly host: ElementRef<HTMLElement> = inject(ElementRef);
  private readonly injector = inject(Injector);
  readonly openingHeld = inject(OpeningHoldService).held;

  readonly candidate = input.required<MemoryCandidate>();
  readonly alongside = input<readonly MemoryCandidate[]>([]);
  readonly onPage = input(false);
  /** The page and a run under it can show the same entry at once, so their element ids differ. */
  readonly cardId = computed(() => (this.onPage() ? '' : RUN_CARD_ID_PREFIX) + this.candidate().id);
  readonly changed = output<MemoryOverview>();
  readonly kept = output<KeptLine>();
  readonly reloaded = output<MemoryOverview>();
  readonly refused = output<void>();
  readonly declined = output<void>();
  readonly lapsed = output<void>();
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
  readonly heardQuote = computed(() => this.onPage() && this.candidate().status === CANDIDATE_WAITING && this.candidate()[HEARD_SEGMENT_MARK] === true);
  readonly rejected = computed(() => this.candidate().status === CANDIDATE_REJECTED || this.candidate().status === CANDIDATE_EXPIRED);
  readonly hasText = computed(() => this.candidate().proposedText.trim().length > 0);
  readonly kindKey = computed(() => (this.candidate().isFact ? OWNER_FACT_KEY : MEMORY_KIND_KEYS[this.candidate().kind]));
  readonly keywordLine = computed(() => joinKeywords(this.candidate().keywords));
  private readonly language = uiLanguage();
  readonly saidOn = computed(() => formatSourceDate(this.candidate().createdUtc, this.language()));
  readonly needsKeywords = computed(() => isAnchoredKind(this.candidate().kind) && this.candidate().keywords.length === 0);
  readonly anchoredDraft = computed(() => isAnchoredKind(this.kindDraft()));
  readonly keywordsProblem = computed(() => (this.anchoredDraft() ? keywordsProblemKey(splitKeywords(this.keywordsDraft())) : null));
  readonly keywordsRefused = computed(() => this.errorKey() === MEMORY_ERROR_KEYS.KeywordsInvalid);
  readonly keywordsInvalid = computed(() => this.keywordsProblem() !== null || this.keywordsRefused());
  readonly canSave = computed(
    () => this.draft().trim().length > 0 && (!this.anchoredDraft() || (splitKeywords(this.keywordsDraft()).length > 0 && this.keywordsProblem() === null)),
  );
  private readonly answered = signal<readonly string[]>([]);
  private readonly open = computed(() => [this.candidate(), ...this.alongside()].filter((candidate) => !this.answered().includes(candidate.id)));
  readonly storedAs = computed(() => this.open().filter((candidate) => candidate.proposedText.trim() && candidate.isFact));
  readonly pasted = computed(() => this.candidate().origin === ORIGIN_PASTED);
  readonly goesAlongKey = computed(() =>
    goesAlongKey(this.editing() ? [this.kindDraft()] : this.open().map((candidate) => candidate.kind)),
  );
  private readonly named = computed(() => {
    const { replacesItemId, replacesText, replacesQuote } = this.candidate();
    // What was heard may be older than the card, so it only takes an entry away and never says how one reads.
    const item = this.service.heard()?.items.find((entry) => entry.id === replacesItemId);
    if (item && item.status !== ITEM_ACTIVE) return null;
    return replacesText ? { text: replacesText, quote: replacesQuote } : null;
  });
  readonly earlier = computed(() => (this.rejected() ? null : this.named()));
  readonly asks = computed(() => this.earlier() !== null);
  // Without keepBoth the server would let the card lapse, because there is nothing left to withdraw.
  private readonly lostEntry = computed(() => !!this.candidate().replacesItemId && this.named() === null);
  readonly acceptKey = computed(() => (this.asks() ? 'ratio.memory.replace.only-new' : this.onPage() ? 'ratio.memory.accept' : 'ratio.memory.yes'));
  readonly rejectKey = computed(() => (this.asks() ? 'ratio.memory.replace.not-new' : this.onPage() ? 'ratio.memory.reject' : 'ratio.memory.no'));
  readonly edited = computed(
    () =>
      this.editing() &&
      (this.draft() !== this.candidate().proposedText || this.kindDraft() !== this.candidate().kind || this.keywordsDraft() !== joinKeywords(this.candidate().keywords)),
  );

  constructor() {
    kcReportUnsavedInput({ input: () => this.onPage() && this.edited() });
    reportLostByReload(() => !this.onPage() && this.edited());
  }

  ngOnInit(): void {
    if (!this.rejected() && this.needsKeywords() && this.candidate().origin === ORIGIN_PASTED) {
      this.startEdit();
    }
  }

  accept(): void {
    this.send(this.decideAll(ACCEPT, (candidate) => this.sayKept(candidate, candidate.proposedText), this.lostEntry() ? { keepBoth: true } : null));
  }

  keepBoth(): void {
    this.send(this.decideAll(ACCEPT, (candidate) => this.sayKept(candidate, candidate.proposedText), { keepBoth: true }));
  }

  startEdit(): void {
    this.draft.set(this.candidate().proposedText);
    this.kindDraft.set(this.candidate().kind);
    this.keywordsDraft.set(joinKeywords(this.candidate().keywords));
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

  save(keepBoth = false): void {
    const keywords = this.anchoredDraft() ? { keywords: splitKeywords(this.keywordsDraft()) } : {};
    const keeping = keepBoth || this.lostEntry() ? { keepBoth: true } : {};
    this.send(
      this.service.decide(this.candidate().id, CHANGE, this.draft(), { kind: this.kindDraft(), textKind: this.draftKind(), ...keywords, ...keeping }),
      () => this.sayKept(this.candidate(), this.draft()),
    );
  }

  reject(): void {
    this.send(this.decideAll(REJECT), () => this.declined.emit());
  }

  remove(): void {
    this.send(this.service.deleteCandidate(this.candidate().id));
  }

  /** Stored in English for the model unless it is a fact, pasted or written by the owner, so the owner's sentence is said instead. */
  private sayKept(candidate: MemoryCandidate, stored: string): void {
    const fromSentence = stored === candidate.proposedText && !candidate.isFact && candidate.origin !== ORIGIN_PASTED;
    this.kept.emit({ text: fromSentence ? candidate.originQuote : stored, fromSentence });
  }

  // One after the other; a second try, also with the other answer, leaves out what the server has already taken.
  private decideAll(decision: MemoryDecision, taken?: (candidate: MemoryCandidate) => void, change: MemoryChange | null = null): Observable<MemoryOverview> {
    const decisions = this.open().map((candidate) =>
      this.service.decide(candidate.id, decision, null, change).pipe(
        tap(() => {
          this.answered.update((ids) => [...ids, candidate.id]);
          taken?.(candidate);
        }),
      ),
    );
    return concat(...decisions).pipe(last());
  }

  private send(request: Observable<MemoryOverview>, then?: () => void): void {
    this.started.emit();
    this.busy.set(true);
    this.errorKey.set(null);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (overview) => {
        this.busy.set(false);
        this.editing.set(false);
        then?.();
        this.changed.emit(overview);
      },
      error: (error: unknown) => {
        this.busy.set(false);
        const key = memoryCardErrorKey(error, this.onPage());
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

  private reload(): void {
    this.service
      .overview()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ next: (overview) => this.reloaded.emit(overview) });
  }
}
