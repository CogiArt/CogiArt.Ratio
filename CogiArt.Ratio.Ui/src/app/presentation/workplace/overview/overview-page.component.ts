// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The start page after sign-in, made to be read at a glance, built from the overview blocks of CogiArt.Common. Above stands only what
 * asks something of the owner: the cards of conversations that wait for the owner's yes, of conversations to check in an app and of
 * proposals of the memory that wait for a yes (each only while its number is above zero or its reading failed; a failed reading of the
 * conversations is told on the waiting card alone), and the card of the model while none is set up or it could not be read. Below them
 * stand today's offer of help (ratio-promise-offer), hidden while a conversation waits for the owner's yes, and the list "Still open"
 * (ratio-open-items), then the latest conversations and the waiting proposals (the latter only while there is a proposal or a shown
 * guess, or the memory could not be read; a proposal is named by the owner's own sentence, a fact about the owner by its proposed text), each row leading to its item, and last the cards of the remembered items and of a ready
 * model. The number of proposals also holds the shown guesses of the weekly reading, which have no rows here. While nothing is there,
 * a line above names the next step: the AI access, else a question. The conversations are the ones the frame keeps loaded (the server
 * holds them in memory only, so there is no chart over days); each card shows its own loading, error and retry. When the focused
 * element of a card leaves the page, because the card moved, vanished or started loading, the focus goes to the page heading.
 */
import { DOCUMENT, NgTemplateOutlet } from '@angular/common';
import {
  afterEveryRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { kcSessionKind, KcSessionKindValue } from '@cogiart/common/core';
import { LanguageService } from '@cogiart/common/language';
import {
  KcOverviewFigureComponent,
  KcOverviewGridComponent,
  KcOverviewHeadComponent,
  KcOverviewListComponent,
  KcOverviewRow,
  KcOverviewTileComponent,
} from '@cogiart/common/overview';
import { ConversationsStore } from '../../../application/conversations/conversations.store';
import { MemoryService } from '../../../application/memory/memory.service';
import { AssistantModelService } from '../../../application/settings/assistant-model.service';
import { MEMORY_URL, RATIO_URL, SETTINGS_SECTION_PARAMETER, SETTINGS_URL } from '../../../domain/constants/app-paths.constants';
import { CONVERSATION_PARAMETER, CURRENT_CONVERSATION } from '../../../domain/constants/conversation.constants';
import { STOPPED, WORKING } from '../../../domain/constants/run.constants';
import { MEMORY_KIND_KEYS } from '../../../domain/constants/memory.constants';
import { SETTINGS_SECTION_AI } from '../../../domain/constants/settings-sections.constants';
import { chipsOf, isWaiting, needsCheck } from '../../../domain/helpers/conversation-card.helper';
import {
  conversationsToCheck,
  keptItems,
  latestConversations,
  OVERVIEW_ROW_COUNT,
  waitingConversations,
  waitingSuggestions,
} from '../../../domain/helpers/overview.helper';
import { ConversationOverview } from '../../../domain/models/conversations/conversation-overview.interface';
import { MemoryCandidate } from '../../../domain/models/memory/memory-candidate.interface';
import { MemoryOverview } from '../../../domain/models/memory/memory-overview.interface';
import { AssistantModel } from '../../../domain/models/settings/assistant-model.interface';
import {
  CONVERSATION_STATE_ICONS,
  CONVERSATIONS_FAILED_KEY,
  MEMORY_FAILED_KEY,
  MODEL_FAILED_KEY,
  OVERVIEW_ICONS,
  STATE_ANSWERED_KEY,
  STATE_STOPPED_KEY,
  UNTITLED_KEY,
} from './overview.constants';
import { OpenItemsComponent } from './open-items/open-items.component';
import { PromiseOfferComponent } from './promise-offer/promise-offer.component';

@Component({
  selector: 'ratio-overview-page',
  imports: [
    TranslateModule,
    RouterLink,
    NgTemplateOutlet,
    KcOverviewHeadComponent,
    KcOverviewGridComponent,
    KcOverviewTileComponent,
    KcOverviewFigureComponent,
    KcOverviewListComponent,
    OpenItemsComponent,
    PromiseOfferComponent,
  ],
  templateUrl: './overview-page.component.html',
  styleUrl: './overview-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(focusin)': 'holdFocus($event)', '(focusout)': 'releaseFocus($event)' },
})
export class OverviewPageComponent {
  private readonly store = inject(ConversationsStore);
  private readonly memoryService = inject(MemoryService);
  private readonly models = inject(AssistantModelService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly document = inject(DOCUMENT);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private focusedInCard: Element | null = null;
  private readonly languageChange = toSignal(this.translate.onLangChange);

  protected readonly language = inject(LanguageService).language;
  protected readonly icons = OVERVIEW_ICONS;
  protected readonly ratioUrl = RATIO_URL;
  protected readonly memoryUrl = MEMORY_URL;
  protected readonly settingsUrl = SETTINGS_URL;
  protected readonly aiQuery = { [SETTINGS_SECTION_PARAMETER]: SETTINGS_SECTION_AI };
  protected readonly newQuestionQuery = { [CONVERSATION_PARAMETER]: CURRENT_CONVERSATION };
  protected readonly ownSettings = kcSessionKind() === KcSessionKindValue.OWN;

  private readonly openItems = viewChild(OpenItemsComponent);
  private readonly offer = viewChild(PromiseOfferComponent);
  protected readonly conversations = computed(() => (this.store.loaded() ? this.store.conversations() : null));
  protected readonly conversationsErrorKey = computed(() =>
    !this.store.loaded() && this.store.failed() ? CONVERSATIONS_FAILED_KEY : null,
  );
  protected readonly keptDays = this.store.keptDays;
  protected readonly memory = signal<MemoryOverview | null>(null);
  protected readonly memoryErrorKey = signal<string | null>(null);
  protected readonly model = signal<AssistantModel | null>(null);
  protected readonly modelErrorKey = signal<string | null>(null);

  protected readonly waiting = computed(() => waitingConversations(this.conversations() ?? []).length);
  protected readonly toCheck = computed(() => conversationsToCheck(this.conversations() ?? []).length);
  private readonly suggestions = computed(() => {
    const memory = this.memory();
    return memory === null ? [] : waitingSuggestions(memory);
  });
  protected readonly guessed = this.memoryService.shownGuesses;
  protected readonly suggested = computed(() => this.suggestions().length + this.guessed());
  protected readonly remembered = computed(() => {
    const memory = this.memory();
    return memory === null ? 0 : keptItems(memory);
  });
  protected readonly recentRows = computed<readonly KcOverviewRow[]>(() => {
    this.languageChange();
    return latestConversations(this.conversations() ?? []).map((entry) => this.conversationRow(entry));
  });
  protected readonly openConversationRows = computed<readonly KcOverviewRow[] | null>(() => {
    this.languageChange();
    const conversations = this.conversations();
    if (conversations === null) return null;

    return [...waitingConversations(conversations), ...conversationsToCheck(conversations)].map((entry) => this.conversationRow(entry));
  });
  protected readonly suggestionRows = computed<readonly KcOverviewRow[]>(() => {
    this.languageChange();
    return this.suggestions()
      .slice(0, OVERVIEW_ROW_COUNT)
      .map((candidate) => this.suggestionRow(candidate));
  });
  protected readonly waitingShown = computed(() => this.conversationsErrorKey() !== null || this.waiting() > 0);
  protected readonly suggestedShown = computed(
    () => this.memoryErrorKey() !== null || (this.memory() !== null && this.suggested() > 0),
  );
  protected readonly suggestionsShown = computed(
    () => this.memoryErrorKey() !== null || (this.memory() !== null && (this.suggestions().length > 0 || this.guessed() > 0)),
  );
  /** While a model that was never read is read again after a failure, the card stays above. */
  protected readonly modelAbove = linkedSignal<{ failed: boolean; model: AssistantModel | null }, boolean>({
    source: () => ({ failed: this.modelErrorKey() !== null, model: this.model() }),
    computation: ({ failed, model }, previous) => failed || (model === null ? (previous?.value ?? false) : !model.configured),
  });
  protected readonly nothingYet = computed(() => {
    const memory = this.memory();
    return (
      this.conversations()?.length === 0 &&
      memory !== null &&
      memory.items.length === 0 &&
      memory.candidates.length === 0 &&
      this.guessed() === 0 &&
      this.model() !== null
    );
  });

  constructor() {
    afterEveryRender(() => this.rescueFocus());
    this.reloadAll();
  }

  protected holdFocus(event: FocusEvent): void {
    const target = event.target as Element;
    this.focusedInCard = target.closest('kc-overview-tile') === null ? null : target;
  }

  /** A browser may report the loss of focus of an element it removes: only an element that stays on the page was left by the owner. */
  protected releaseFocus(event: FocusEvent): void {
    const target = event.target as Element;
    queueMicrotask(() => {
      if (target === this.focusedInCard && target.isConnected && this.document.activeElement !== target) this.focusedInCard = null;
    });
  }

  protected reload(): void {
    this.memoryService.recountOpen();
    this.reloadAll();
  }

  protected reloadAll(): void {
    this.loadConversations();
    this.loadMemory();
    this.loadModel();
    this.openItems()?.reload();
    this.offer()?.reload();
  }

  protected reloadOffer(): void {
    this.offer()?.reload();
  }

  protected loadConversations(): void {
    this.store.load();
  }

  protected loadMemory(): void {
    this.memoryErrorKey.set(null);
    this.memoryService
      .overview()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (memory) => this.memory.set(memory),
        error: () => this.memoryErrorKey.set(this.memory() === null ? MEMORY_FAILED_KEY : null),
      });
  }

  protected loadModel(): void {
    this.modelErrorKey.set(null);
    this.models
      .read()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (model) => this.model.set(model),
        error: () => this.modelErrorKey.set(MODEL_FAILED_KEY),
      });
  }

  protected count(value: number): string {
    return new Intl.NumberFormat(this.language()).format(value);
  }

  private rescueFocus(): void {
    if (this.focusedInCard === null || this.focusedInCard.isConnected) return;
    this.focusedInCard = null;
    const heading = this.host.querySelector('h1');
    if (heading === null || (this.document.activeElement !== null && this.document.activeElement !== this.document.body)) return;
    heading.tabIndex = -1;
    heading.focus();
  }

  private conversationRow(entry: ConversationOverview): KcOverviewRow {
    const stopped = entry.status === STOPPED || entry.somethingNotDone;
    let state: keyof typeof CONVERSATION_STATE_ICONS = stopped ? 'stopped' : 'answered';
    if (needsCheck(entry)) state = 'check';
    if (entry.status === WORKING) state = 'working';
    if (isWaiting(entry)) state = 'waiting';
    const labelKey = chipsOf(entry)[0]?.key ?? (stopped ? STATE_STOPPED_KEY : STATE_ANSWERED_KEY);
    return {
      id: entry.id,
      icon: CONVERSATION_STATE_ICONS[state],
      iconLabel: this.translate.instant(labelKey),
      title: entry.title || this.translate.instant(UNTITLED_KEY),
      time: this.timeOf(entry.startedUtc),
      path: RATIO_URL,
      query: { [CONVERSATION_PARAMETER]: entry.current ? CURRENT_CONVERSATION : entry.id },
    };
  }

  private suggestionRow(candidate: MemoryCandidate): KcOverviewRow {
    return {
      id: candidate.id,
      icon: OVERVIEW_ICONS.suggestions,
      iconLabel: this.translate.instant(MEMORY_KIND_KEYS[candidate.kind]),
      title: (candidate.isFact && candidate.proposedText.trim()) || candidate.originQuote,
      time: this.timeOf(candidate.createdUtc),
      path: MEMORY_URL,
    };
  }

  private timeOf(utc: string): string {
    const moment = new Date(utc);
    const parts: Intl.DateTimeFormatOptions =
      moment.toDateString() === new Date().toDateString() ? { hour: '2-digit', minute: '2-digit' } : { day: '2-digit', month: '2-digit' };
    return new Intl.DateTimeFormat(this.language(), parts).format(moment);
  }
}
