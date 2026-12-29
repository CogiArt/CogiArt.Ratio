// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One guess of the weekly reading as a card: the question, the owner's own message with its date and a link to the conversation, the
 * matter (editable), an optional month and the answers yes and no. A new list with the same guess keeps what the owner changed. An edited matter counts as typed only as long as every change was
 * typed or dictated (rule 6). The card sends the answer itself.
 * @param guess - The guess shown
 * @param kept - Emits the memory overview the server answered the yes with
 * @param missed - Emits when an answer met a guess that is not there any more
 * @param draft - The matter in the field
 * @param month - The chosen month, 1 to 12, or null
 * @param busy - True while an answer is on its way
 * @param errorKey - The i18n key of the last refusal, or null
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, linkedSignal, output, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { KcRefuseHeldKeyDirective } from '@cogiart/common/core';
import { KcIconBookOpenComponent, KcNoteCardComponent } from '@cogiart/common/frame';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { OpeningHoldService } from '../../../../application/conversations/opening-hold.service';
import { LongTurnService } from '../../../../application/memory/long-turn.service';
import { LongTurnStore } from '../../../../application/memory/long-turn.store';
import { memoryCardErrorKey } from '../../../../application/memory/memory-error.helper';
import { MemoryService } from '../../../../application/memory/memory.service';
import { RATIO_URL } from '../../../../domain/constants/app-paths.constants';
import { CONVERSATION_PARAMETER } from '../../../../domain/constants/conversation.constants';
import { GUESS_KEYWORDS_INVALID_KEY, GUESS_MATTER_MAX_CHARS, GUESS_TEXT_INVALID_KEY, GUESS_TURN_KEYS, MONTHS } from '../../../../domain/constants/long-turn.constants';
import { MEMORY_ERROR_KEYS, MEMORY_ERROR_NOT_FOUND_KEY } from '../../../../domain/constants/memory.constants';
import { PASTED, RequestSegmentKind } from '../../../../domain/constants/run.constants';
import { formatSourceDate } from '../../../../domain/helpers/source-date.helper';
import { TypedEditTracker } from '../../../../domain/helpers/typed-edit-tracker';
import { TYPED_EDIT_KIND } from '../../../../domain/helpers/typed-edit.helper';
import { MemoryGuess } from '../../../../domain/models/memory/memory-guess.interface';
import { MemoryOverview } from '../../../../domain/models/memory/memory-overview.interface';
import { refuseHeldEnter } from '../../../shared/held-key.helper';

@Component({
  selector: 'ratio-guess-card',
  imports: [TranslateModule, RouterLink, KcNoteCardComponent, KcIconBookOpenComponent, KcRefuseHeldKeyDirective],
  templateUrl: './guess-card.component.html',
  styleUrl: './guess-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GuessCardComponent {
  private readonly service = inject(LongTurnService);
  private readonly store = inject(LongTurnStore);
  private readonly memory = inject(MemoryService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly languageChange = toSignal(this.translate.onLangChange);
  readonly openingHeld = inject(OpeningHoldService).held;

  readonly guess = input.required<MemoryGuess>();
  readonly kept = output<MemoryOverview>();
  readonly missed = output();
  private readonly matter = computed(() => this.guess().matter);
  readonly draft = linkedSignal(() => this.matter());
  private readonly draftKind = signal<RequestSegmentKind>(TYPED_EDIT_KIND);
  readonly edits = new TypedEditTracker();
  readonly month = signal<number | null>(null);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly maxChars = GUESS_MATTER_MAX_CHARS;
  readonly refuseHeldEnter = refuseHeldEnter;
  readonly ratioUrl = RATIO_URL;
  readonly keys = computed(() => GUESS_TURN_KEYS[this.guess().turn]);
  readonly conversationQuery = computed(() => ({ [CONVERSATION_PARAMETER]: this.guess().conversationId }));
  readonly date = computed(() => {
    this.languageChange();
    return formatSourceDate(this.guess().messageUtc, this.translate.currentLang);
  });
  readonly months = computed(() => {
    this.languageChange();
    const format = new Intl.DateTimeFormat(this.translate.currentLang, { month: 'long', timeZone: 'UTC' });
    return MONTHS.map((value) => ({ value, name: format.format(Date.UTC(2000, value - 1, 1)) }));
  });
  readonly canKeep = computed(() => this.draft().trim().length > 0);
  readonly edited = computed(() => this.draft() !== this.guess().matter || this.month() !== null);

  onDraft(event: Event): void {
    const previous = this.draft();
    const next = (event.target as HTMLTextAreaElement).value;
    this.draft.set(next);
    if (!this.edits.isTyped(event, previous, next)) {
      this.draftKind.set(PASTED);
    }
  }

  onMonth(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    this.month.set(value === '' ? null : Number(value));
  }

  yes(): void {
    const id = this.guess().id;
    const month = this.month();
    const answer = { matter: this.draft(), textKind: this.draftKind(), ...(month === null ? {} : { month }) };
    this.send(this.service.yes(id, answer), (overview) => {
      this.memory.counted(overview);
      this.store.answered(id);
      this.kept.emit(overview);
    });
  }

  no(): void {
    this.send(this.store.no(this.guess().id), () => undefined);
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
          this.store.missing();
          this.missed.emit();
        } else {
          this.errorKey.set(this.ownKey(key));
        }
      },
    });
  }

  private ownKey(key: string): string {
    if (key === MEMORY_ERROR_KEYS.KeywordsInvalid) return GUESS_KEYWORDS_INVALID_KEY;
    return key === MEMORY_ERROR_KEYS.TextInvalid ? GUESS_TEXT_INVALID_KEY : key;
  }
}
