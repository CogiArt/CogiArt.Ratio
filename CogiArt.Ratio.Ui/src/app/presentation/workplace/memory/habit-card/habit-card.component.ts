// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One supposed habit as a card: the question, the owner's own messages it rests on with their dates and links, the sentence as it would
 * be remembered (editable), what kind of entry it becomes (to be chosen when none was proposed), keywords for a project, and the answers
 * yes and no. A no asks for the reason first. A new state with the same habit keeps what the owner changed. An edited sentence counts as
 * typed only as long as every change was typed or dictated (rule 6). The card sends the answer itself.
 * @param habit - The habit shown
 * @param kept - Emits the memory overview the server answered the yes with
 * @param missed - Emits when an answer met a habit that is not there any more
 * @param draft - The sentence in the field
 * @param edited - True while something differs from the proposal; it is reported as unsaved input
 * @param kind - The chosen or proposed kind, or null while the owner has to choose
 * @param keywords - The keyword field, sent for a project only
 * @param refusing - True while the reasons of a no are offered
 * @param busy - True while an answer is on its way
 * @param errorKey - The i18n key of the last refusal, or null
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, Injector, input, linkedSignal, output, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { KcRefuseHeldKeyDirective, kcReportUnsavedInput } from '@cogiart/common/core';
import { KcIconBookOpenComponent, KcNoteCardComponent } from '@cogiart/common/frame';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { OpeningHoldService } from '../../../../application/conversations/opening-hold.service';
import { HabitService } from '../../../../application/memory/habit.service';
import { HabitStore } from '../../../../application/memory/habit.store';
import { memoryCardErrorKey } from '../../../../application/memory/memory-error.helper';
import { MemoryService } from '../../../../application/memory/memory.service';
import { RATIO_URL } from '../../../../domain/constants/app-paths.constants';
import { CONVERSATION_PARAMETER } from '../../../../domain/constants/conversation.constants';
import { HABIT_KINDS, HABIT_REFUSALS, HabitRefusal } from '../../../../domain/constants/habit.constants';
import { MEMORY_ERROR_NOT_FOUND_KEY, MEMORY_ITEM_MAX_CHARS, MEMORY_KIND_KEYS, MemoryKind } from '../../../../domain/constants/memory.constants';
import { PASTED, RequestSegmentKind } from '../../../../domain/constants/run.constants';
import { isAnchoredKind, joinKeywords, keywordsProblemKey, splitKeywords } from '../../../../domain/helpers/memory-keywords.helper';
import { formatSourceDate } from '../../../../domain/helpers/source-date.helper';
import { TypedEditTracker } from '../../../../domain/helpers/typed-edit-tracker';
import { TYPED_EDIT_KIND } from '../../../../domain/helpers/typed-edit.helper';
import { MemoryHabit } from '../../../../domain/models/memory/memory-habit.interface';
import { MemoryOverview } from '../../../../domain/models/memory/memory-overview.interface';
import { refuseHeldEnter } from '../../../shared/held-key.helper';
import { focusAfterRender } from '../focus-after-render.helper';

@Component({
  selector: 'ratio-habit-card',
  imports: [TranslateModule, RouterLink, KcNoteCardComponent, KcIconBookOpenComponent, KcRefuseHeldKeyDirective],
  templateUrl: './habit-card.component.html',
  styleUrl: './habit-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HabitCardComponent {
  private readonly service = inject(HabitService);
  private readonly store = inject(HabitStore);
  private readonly memory = inject(MemoryService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly languageChange = toSignal(this.translate.onLangChange);
  readonly openingHeld = inject(OpeningHoldService).held;

  readonly habit = input.required<MemoryHabit>();
  readonly kept = output<MemoryOverview>();
  readonly missed = output();
  private readonly sentence = computed(() => this.habit().sentence);
  private readonly proposedKind = computed(() => this.habit().kind);
  private readonly proposedKeywords = computed(() => joinKeywords(this.habit().keywords));
  readonly draft = linkedSignal(() => this.sentence());
  readonly kind = linkedSignal<MemoryKind | null>(() => this.proposedKind());
  readonly keywords = linkedSignal(() => this.proposedKeywords());
  private readonly draftKind = signal<RequestSegmentKind>(TYPED_EDIT_KIND);
  readonly edits = new TypedEditTracker();
  readonly refusing = signal(false);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly maxChars = MEMORY_ITEM_MAX_CHARS;
  readonly kinds = HABIT_KINDS;
  readonly kindKeys = MEMORY_KIND_KEYS;
  readonly refusals = HABIT_REFUSALS;
  readonly refuseHeldEnter = refuseHeldEnter;
  readonly ratioUrl = RATIO_URL;
  readonly messages = computed(() => {
    this.languageChange();
    return this.habit().messages.map((message) => ({
      runId: message.runId,
      text: message.text,
      date: formatSourceDate(message.sentUtc, this.translate.currentLang),
      query: { [CONVERSATION_PARAMETER]: message.conversationId },
    }));
  });
  readonly anchored = computed(() => {
    const kind = this.kind();
    return kind !== null && isAnchoredKind(kind);
  });
  readonly keywordsProblem = computed(() => (this.anchored() ? keywordsProblemKey(splitKeywords(this.keywords())) : null));
  readonly canKeep = computed(
    () =>
      this.kind() !== null &&
      this.draft().trim().length > 0 &&
      (!this.anchored() || (splitKeywords(this.keywords()).length > 0 && this.keywordsProblem() === null)),
  );
  readonly edited = computed(
    () => this.draft() !== this.sentence() || this.kind() !== this.proposedKind() || this.keywords() !== this.proposedKeywords(),
  );

  constructor() {
    kcReportUnsavedInput({ input: () => this.edited() });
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
    const value = (event.target as HTMLSelectElement).value;
    this.kind.set(HABIT_KINDS.find((kind) => kind === value) ?? null);
  }

  onKeywords(event: Event): void {
    this.keywords.set((event.target as HTMLTextAreaElement).value);
  }

  /** The buttons change places, so the focus follows: to the question, or back to the no. */
  askReason(event: MouseEvent, refusing: boolean): void {
    if (this.isSecondClick(event)) return;
    this.refusing.set(refusing);
    focusAfterRender(this.host.nativeElement, this.injector, refusing ? '.ratio-habit-why' : '.ratio-habit-no');
  }

  yes(event: MouseEvent): void {
    const kind = this.kind();
    if (kind === null || this.isSecondClick(event)) return;
    const id = this.habit().id;
    const keywords = this.anchored() ? { keywords: splitKeywords(this.keywords()) } : {};
    this.send(this.service.yes(id, { text: this.draft(), kind, textKind: this.draftKind(), ...keywords }), (overview) => {
      this.memory.counted(overview);
      this.store.kept(id);
      this.kept.emit(overview);
    });
  }

  no(event: MouseEvent, reason: HabitRefusal): void {
    if (this.isSecondClick(event)) return;
    this.send(this.store.no(this.habit().id, reason), () => undefined);
  }

  /** The second click of a double click would hit the button that took the place of the first. A key press counts no clicks. */
  private isSecondClick(event: MouseEvent): boolean {
    return event.detail > 1;
  }

  private send<T>(request: Observable<T>, then: (answer: T) => void): void {
    this.busy.set(true);
    this.errorKey.set(null);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (answer) => {
        this.busy.set(false);
        then(answer);
      },
      error: (error: unknown) => {
        this.busy.set(false);
        const key = memoryCardErrorKey(error, true);
        if (key === MEMORY_ERROR_NOT_FOUND_KEY) {
          this.store.missing(this.habit().id);
          this.missed.emit();
        } else {
          this.errorKey.set(key);
        }
      },
    });
  }
}
