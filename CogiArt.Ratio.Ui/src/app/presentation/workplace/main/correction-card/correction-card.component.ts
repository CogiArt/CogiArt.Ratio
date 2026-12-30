// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The question under a run that changed a draft: does this hold from now on? The field holds the owner's own words, with the kind of text
 * in front when Dictor named it; what stands there is stored as it is. Three answers: remember it, change an existing rule (offered only
 * when there is one), or only this time. Without an answer nothing is stored. An edited text counts as typed only as long as every change
 * was typed or dictated (rule 6). The card sends the answer itself.
 * @param question - The owner's words and the kind of text
 * @param runId - The run the question stands under
 * @param kept - Emits the text that holds from now on
 * @param declined - Emits when the owner said only this time
 * @param started - Emits when an answer is sent
 * @param missed - Emits when the question is not open any more
 * @param rules - The preferences and rules that apply now, read when the card opens; none while they cannot be read
 * @param changing - True while the owner changes an existing rule
 * @param ruleId - The rule chosen to change
 * @param draft - The text in the field
 * @param busy - True while an answer is on its way
 * @param errorKey - The i18n key of the last refusal, or null
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, Injector, input, linkedSignal, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { KcRefuseHeldKeyDirective } from '@cogiart/common/core';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { OpeningHoldService } from '../../../../application/conversations/opening-hold.service';
import { memoryCardErrorKey } from '../../../../application/memory/memory-error.helper';
import { MemoryService } from '../../../../application/memory/memory.service';
import { CHANGE_RULE, ONLY_THIS_TIME, REMEMBER, TEMPLATE_RULE_KEYS } from '../../../../domain/constants/correction.constants';
import { ITEM_ACTIVE, MEMORY_ERROR_NOT_FOUND_KEY, MEMORY_ITEM_MAX_CHARS } from '../../../../domain/constants/memory.constants';
import { PASTED, RequestSegmentKind } from '../../../../domain/constants/run.constants';
import { isAnchoredKind } from '../../../../domain/helpers/memory-keywords.helper';
import { TypedEditTracker } from '../../../../domain/helpers/typed-edit-tracker';
import { TYPED_EDIT_KIND } from '../../../../domain/helpers/typed-edit.helper';
import { CorrectionAnswer } from '../../../../domain/models/memory/correction-answer.interface';
import { CorrectionQuestion } from '../../../../domain/models/memory/correction-question.interface';
import { MemoryItem } from '../../../../domain/models/memory/memory-item.interface';
import { refuseHeldEnter } from '../../../shared/held-key.helper';
import { focusAfterRender } from '../../memory/focus-after-render.helper';

@Component({
  selector: 'ratio-correction-card',
  imports: [TranslateModule, KcRefuseHeldKeyDirective],
  templateUrl: './correction-card.component.html',
  styleUrl: './correction-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(keydown.escape)': 'onEscape($event)' },
})
export class CorrectionCardComponent implements OnInit {
  private readonly service = inject(MemoryService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly host: ElementRef<HTMLElement> = inject(ElementRef);
  private readonly injector = inject(Injector);
  readonly openingHeld = inject(OpeningHoldService).held;

  readonly question = input.required<CorrectionQuestion>();
  readonly runId = input.required<string>();
  readonly kept = output<string>();
  readonly declined = output();
  readonly started = output();
  readonly missed = output();
  // The run is read again while the card stands; the same question must not take back what the owner wrote.
  private readonly words = computed(() => this.question().words);
  private readonly template = computed(() => this.question().template);
  readonly draft = linkedSignal(() => this.proposal(this.words(), this.template()));
  private readonly draftKind = signal<RequestSegmentKind>(TYPED_EDIT_KIND);
  readonly edits = new TypedEditTracker();
  readonly rules = signal<readonly MemoryItem[]>([]);
  readonly changing = signal(false);
  readonly ruleId = signal<string | null>(null);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly maxChars = MEMORY_ITEM_MAX_CHARS;
  readonly refuseHeldEnter = refuseHeldEnter;
  private readonly rule = computed(() => this.rules().find((rule) => rule.id === this.ruleId()));
  readonly canSave = computed(() => {
    const text = this.draft().trim();
    return text.length > 0 && (!this.changing() || text !== this.rule()?.text);
  });

  ngOnInit(): void {
    this.readRules();
  }

  onDraft(event: Event): void {
    const previous = this.draft();
    const next = (event.target as HTMLTextAreaElement).value;
    this.draft.set(next);
    if (!this.edits.isTyped(event, previous, next)) {
      this.draftKind.set(PASTED);
    }
  }

  onRule(event: Event): void {
    this.choose((event.target as HTMLSelectElement).value);
  }

  openRules(): void {
    this.changing.set(true);
    this.choose(this.rules()[0].id);
    focusAfterRender(this.host.nativeElement, this.injector, '.ratio-correction-rule');
  }

  closeRules(): void {
    this.changing.set(false);
    this.write(this.proposal(this.words(), this.template()));
    focusAfterRender(this.host.nativeElement, this.injector, '.ratio-correction-change');
  }

  onEscape(event: Event): void {
    if (!this.changing() || this.busy() || (event as KeyboardEvent).isComposing) return;
    event.preventDefault();
    event.stopPropagation();
    this.closeRules();
  }

  remember(): void {
    const text = this.draft().trim();
    this.send({ answer: REMEMBER, text, textKind: this.draftKind() }, () => this.kept.emit(text));
  }

  change(): void {
    const text = this.draft().trim();
    const itemId = this.rule()?.id;
    this.send({ answer: CHANGE_RULE, itemId, text, textKind: this.draftKind() }, () => this.kept.emit(text));
  }

  once(): void {
    this.send({ answer: ONLY_THIS_TIME }, () => this.declined.emit());
  }

  private readRules(then: () => void = () => undefined): void {
    this.service
      .overview()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ items }) => {
          this.rules.set(items.filter((item) => item.status === ITEM_ACTIVE && !item.isFact && !isAnchoredKind(item.kind)));
          then();
        },
        error: () => undefined,
      });
  }

  // The chosen rule was withdrawn meanwhile: what the owner wrote stays, and can be kept as a new rule.
  private leaveGoneRule(): void {
    if (!this.changing() || this.rule()) return;
    this.changing.set(false);
    focusAfterRender(this.host.nativeElement, this.injector, '.ratio-correction-text');
  }

  private choose(ruleId: string): void {
    this.ruleId.set(ruleId);
    this.write(this.rule()?.text ?? '');
  }

  private write(text: string): void {
    this.draft.set(text);
    this.draftKind.set(TYPED_EDIT_KIND);
    this.edits.reset();
    this.errorKey.set(null);
  }

  private proposal(words: string, template: CorrectionQuestion['template']): string {
    return template ? this.translate.instant(TEMPLATE_RULE_KEYS[template], { text: words }) : words;
  }

  private send(answer: CorrectionAnswer, then: () => void): void {
    this.started.emit();
    this.busy.set(true);
    this.errorKey.set(null);
    this.service
      .answerCorrection(this.runId(), answer)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.busy.set(false);
          then();
        },
        error: (error: unknown) => {
          this.busy.set(false);
          const key = memoryCardErrorKey(error, false);
          this.errorKey.set(key);
          if (key === MEMORY_ERROR_NOT_FOUND_KEY) {
            this.readRules(() => this.leaveGoneRule());
            this.missed.emit();
          }
        },
      });
  }
}
