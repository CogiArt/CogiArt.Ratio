// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The memory part under one run, shown only when there is something to tell: nothing while the pass runs, when it noted nothing (also after a cancel) or when it is late; a pass that failed says that it could not check; the memory full (a command was not saved), a command that could not be noted (also when something else was noted) or the
 * memory not available as notices; the items stored by the owner's command in this run (Undo and Change, with a hint when one may contradict an item that stays active, which the owner can withdraw there; the hint goes once the stored item is undone; after a withdrawal, also one that found the earlier entry already gone, a status line stands in its place); the candidates offered
 * under the run, those of one sentence on one card (Keep, Change, Reject; a decided card leaves, and after a kept one a line with what is remembered stays: the stored text, or for the owner's sentence that something was remembered from it, once per sentence); and, folded and only when a project or decision was among them, the items named by a keyword, each with its kind and the keywords that chose it, and apart from them those that only went along because they are close in meaning, with notices when more matched than fit and when pasted text named known ones; a line when the model made a search sentence from the owner's last messages. Decided cards and
 * undone items are kept here, so the run view needs no new read; a card whose replaced item changed meanwhile is refreshed from the
 * overview the card reads again. When the conversation has too many proposals for cards, one line with the number of the others (Normal) or
 * one collecting card (Many) leads to its list on the memory page; only the run the conversation log chooses shows it, and at 0 it is gone.
 * @param memory - The run's memory part from the run API
 * @param offered - The offered candidates still undecided
 * @param offeredCards - The same candidates by card
 * @param stored - The items stored by command, as the last overview showed them
 * @param settled - The stored items whose earlier entry the owner has withdrawn from the hint; kept here, because a new read drops the hint
 * @param alreadyGone - The stored items whose earlier entry a withdrawal from the hint did not find any more
 * @param refresh - Emits when a card was refused (HTTP 409), so the page reads this run's memory part again
 * @param lapsedNotice - True while the notice stays that a change card lapsed because its item changed; the page owns it per run
 * @param lapse - Emits when a card lapsed because its replaced item changed
 * @param activity - Emits when the owner starts any action on a card or item of this run
 * @param showDose - False for a run whose line or collecting card a newer run of the conversation shows
 * @param showCheckFailed - False for a run whose failed pass a later failed one of the conversation speaks for
 * @param conversationId - The conversation the list on the memory page is for
 * @param linkable - False where the memory page cannot be opened from here; the sentence then names the page instead of asking
 * @param runId - The run, for the answer to its question after a changed draft
 * @param newest - True for the last run of the conversation; only there the question after a changed draft is shown
 * @param question - That question, until it is answered
 * @param holds - What holds from now on after a yes to it; the line stays with the way to take it back
 * @param decided - Emits after the owner answered a card, so the number is read again
 */
import { afterNextRender, ChangeDetectionStrategy, Component, computed, ElementRef, inject, Injector, input, linkedSignal, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { CorrectionCardComponent } from '../correction-card/correction-card.component';
import { MemoryContradictionComponent } from '../memory-contradiction/memory-contradiction.component';
import { MemoryCandidateCardComponent } from '../../memory/memory-candidate-card/memory-candidate-card.component';
import { MemoryItemCardComponent } from '../../memory/memory-item-card/memory-item-card.component';
import { focusAfterRender } from '../../memory/focus-after-render.helper';
import { DOSE_MANY, DOSE_NORMAL, ITEM_ACTIVE, MEMORY_CONVERSATION_PARAMETER, MEMORY_KIND_KEYS, MEMORY_UNAVAILABLE, RUN_CARD_ID_PREFIX } from '../../../../domain/constants/memory.constants';
import { MemoryContradiction } from '../../../../domain/models/memory/memory-contradiction.interface';
import { MEMORY_URL } from '../../../../domain/constants/app-paths.constants';
import { cardKey, groupBySentence } from '../../../../domain/helpers/memory-candidate-groups.helper';
import { joinKeywords } from '../../../../domain/helpers/memory-keywords.helper';
import { KeptLine } from '../../../../domain/models/memory/kept-line.interface';
import { MemoryItem } from '../../../../domain/models/memory/memory-item.interface';
import { MemoryCandidate } from '../../../../domain/models/memory/memory-candidate.interface';
import { MemoryOverview } from '../../../../domain/models/memory/memory-overview.interface';
import { RunMemory } from '../../../../domain/models/memory/run-memory.interface';

@Component({
  selector: 'ratio-run-memory',
  imports: [TranslateModule, RouterLink, MemoryCandidateCardComponent, MemoryItemCardComponent, MemoryContradictionComponent, CorrectionCardComponent],
  templateUrl: './run-memory.component.html',
  styleUrl: './run-memory.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RunMemoryComponent {
  private readonly host: ElementRef<HTMLElement> = inject(ElementRef);
  private readonly injector = inject(Injector);
  readonly memory = input.required<RunMemory>();
  readonly lapsedNotice = input(false);
  readonly refresh = output<void>();
  readonly lapse = output<void>();
  readonly activity = output<void>();
  readonly showDose = input(true);
  readonly showCheckFailed = input(true);
  readonly conversationId = input<string | undefined>(undefined);
  readonly linkable = input(true);
  readonly decided = output<void>();
  readonly runId = input('');
  readonly newest = input(false);
  readonly memoryUrl = MEMORY_URL;
  private answerLine: '.ratio-run-memory-saved' | '.ratio-run-memory-declined' | null = null;
  readonly holds = signal<string | null>(null);
  private readonly corrected = signal(false);
  readonly question = computed(() => (this.newest() && !this.corrected() ? (this.memory().correction ?? null) : null));
  readonly dose = computed(() => {
    const { dose, doseCount = 0 } = this.memory();
    if (!this.showDose() || doseCount === 0 || (dose !== DOSE_NORMAL && dose !== DOSE_MANY)) return null;
    const key = dose === DOSE_MANY ? 'collect' : 'more';
    const conversationId = this.conversationId();
    const linked = this.linkable() && conversationId !== undefined;
    return {
      linked,
      collecting: dose === DOSE_MANY,
      textKey: `ratio.memory.dose.${key}${linked ? '' : '-place'}${doseCount === 1 ? '-one' : ''}`,
      linkKey: `ratio.memory.dose.${key}-open`,
      count: doseCount,
    };
  });
  readonly doseQuery = computed(() => ({ [MEMORY_CONVERSATION_PARAMETER]: this.conversationId() }));
  readonly offered = linkedSignal(() => this.memory().offered);
  readonly offeredCards = computed(() => groupBySentence(this.offered()));
  readonly cardKey = cardKey;
  readonly stored = linkedSignal(() => this.memory().stored);
  readonly kindKeys = MEMORY_KIND_KEYS;
  readonly saved = signal<KeptLine[]>([]);
  readonly declined = signal(false);
  readonly settled = signal<readonly string[]>([]);
  readonly alreadyGone = signal<readonly string[]>([]);
  readonly itemGroups = computed(() => {
    const items = this.memory().activeItems;
    return [
      { one: 'ratio.memory.active-in-run-one', many: 'ratio.memory.active-in-run', items: items.filter((item) => item.matchedKeywords.length > 0) },
      { one: 'ratio.memory.offered-in-run-one', many: 'ratio.memory.offered-in-run', items: items.filter((item) => item.byMeaning) },
    ].filter((group) => group.items.length > 0);
  });
  readonly offersFact = computed(() => this.offered().some((candidate) => candidate.isFact));
  readonly unavailable = computed(() => this.memory().state === MEMORY_UNAVAILABLE);

  keywordLine(keywords: readonly string[]): string {
    return joinKeywords(keywords);
  }

  contradiction(item: MemoryItem): MemoryContradiction | undefined {
    if (item.status !== ITEM_ACTIVE) return undefined;
    return this.memory().mayContradict.find((entry) => entry.storedItemId === item.id);
  }

  leave(hint: MemoryContradiction): void {
    const items = this.storedNaming(hint.oldItemId);
    this.alreadyGone.update((gone) => [...gone, ...items]);
    this.focusLine(hint.storedItemId);
    this.refresh.emit();
  }

  // Read before the run is read again, which drops the hints of a gone entry.
  private storedNaming(oldItemId: string): string[] {
    return this.memory().mayContradict.filter((entry) => entry.oldItemId === oldItemId).map((entry) => entry.storedItemId);
  }

  settle(hint: MemoryContradiction, overview: MemoryOverview): void {
    const items = this.storedNaming(hint.oldItemId);
    this.settled.update((settled) => [...settled, ...items]);
    this.refreshStored(overview);
    this.focusLine(hint.storedItemId);
  }

  holdNow(text: string): void {
    this.holds.set(text);
    this.settleCorrection('.ratio-run-memory-holds');
  }

  onlyOnce(): void {
    this.declined.set(true);
    this.settleCorrection('.ratio-run-memory-declined');
  }

  private settleCorrection(line: string): void {
    this.corrected.set(true);
    focusAfterRender(this.host.nativeElement, this.injector, line);
    this.refresh.emit();
  }

  decline(): void {
    this.declined.set(true);
    this.answerLine = '.ratio-run-memory-declined';
  }

  /** Two parts of one sentence give the same line; it says nothing new the second time. */
  remember(line: KeptLine): void {
    this.answerLine = '.ratio-run-memory-saved';
    this.saved.update((saved) => (line.fromSentence && saved.some((said) => said.fromSentence && said.text === line.text) ? saved : [...saved, line]));
  }

  dropCandidates(decided: readonly MemoryCandidate[]): void {
    this.focusAnswer(decided[0].id);
    this.offered.update((candidates) => candidates.filter((candidate) => !decided.includes(candidate)));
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

  // The buttons of an answered card go with it, so the focus moves to the line that says what became of it. A pressed button is disabled
  // while its answer is on its way and has lost the focus to the body by then; a focus anywhere else is the owner's and stays.
  private focusAnswer(cardId: string): void {
    const line = this.answerLine;
    this.answerLine = null;
    const host = this.host.nativeElement;
    const active = document.activeElement;
    const card = host.querySelector(`#ratio-memory-candidate-${RUN_CARD_ID_PREFIX}${cardId}`);
    if (!line || (active && active !== document.body && !card?.contains(active))) return;
    afterNextRender(() => [...host.querySelectorAll<HTMLElement>(line)].at(-1)?.focus(), { injector: this.injector });
  }

  // The button of the hint goes with it, so the focus moves to the line that replaces it, unless the owner is elsewhere by now.
  private focusLine(itemId: string): void {
    afterNextRender(
      () => {
        const host = this.host.nativeElement;
        const active = document.activeElement;
        if (active && active !== document.body && !host.contains(active)) return;
        host.querySelector<HTMLElement>(`#ratio-memory-withdrawn-${itemId}`)?.focus();
      },
      { injector: this.injector },
    );
  }
}
