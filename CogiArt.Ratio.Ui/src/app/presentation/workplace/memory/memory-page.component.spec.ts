// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import { HABIT_ID, HABITS_URL, habitState, memoryHabit } from '../../../testing/habit-fixtures.testing';
import { GUESS_ID, GUESSES_URL, LONG_TURNS_URL, longTurnState, memoryGuess } from '../../../testing/long-turn-fixtures.testing';
import { anchoredCandidate, anchoredItem, CANDIDATE_ID, ITEM_ID, kindCounts, memoryCandidate, memoryItem, memoryOverview } from '../../../testing/memory-fixtures.testing';
import { PROMISES_URL, promiseState } from '../../../testing/promise-fixtures.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { MemoryPageComponent } from './memory-page.component';

describe('MemoryPageComponent', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [MemoryPageComponent], providers: [...ratioTestProviders(), provideRouter([])] });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function flushLongTurns(controller: HttpTestingController, guesses = [] as ReturnType<typeof memoryGuess>[], habits = [] as ReturnType<typeof memoryHabit>[]): void {
    controller.expectOne(LONG_TURNS_URL).flush(longTurnState());
    controller.expectOne(HABITS_URL).flush(habitState({ habits }));
    controller.expectOne(GUESSES_URL).flush({ guesses });
    controller.expectOne(PROMISES_URL).flush(promiseState());
  }

  function render(search: { state: string; modelAvailable: boolean } | null = { state: 'Ready', modelAvailable: true }, guesses = [] as ReturnType<typeof memoryGuess>[]) {
    const fixture = TestBed.createComponent(MemoryPageComponent);
    fixture.detectChanges();
    const controller = TestBed.inject(HttpTestingController);
    const asked = controller.expectOne('/api/memory/vectors');
    if (search) {
      asked.flush(search);
    } else {
      asked.flush(null, { status: 500, statusText: 'Server Error' });
    }
    controller.expectOne('/api/memory/record').flush({ count: 0, keptDays: 400 });
    flushLongTurns(controller, guesses);
    return { fixture, element: fixture.nativeElement as HTMLElement, controller };
  }

  describe('note about the search by keywords', () => {
    function note(search: { state: string; modelAvailable: boolean } | null): HTMLElement | null {
      const { fixture, element, controller } = render(search);
      controller.expectOne('/api/memory').flush(memoryOverview());
      fixture.detectChanges();
      return element.querySelector('#ratio-memory-keywords-only');
    }

    it.each([
      { state: 'Ready', modelAvailable: false },
      { state: 'ExtensionNotInstalled', modelAvailable: true },
    ])('stands quietly while the search by meaning cannot be used ($state, model $modelAvailable)', (search) => {
      const shown = note(search);
      expect(shown?.textContent).toContain('ratio.memory.page.keywords-only');
      expect(shown?.getAttribute('role')).toBeNull();
    });

    it('is absent once the search by meaning works', () => {
      expect(note({ state: 'Ready', modelAvailable: true })).toBeNull();
    });

    it('is absent when the state cannot be read', () => {
      expect(note(null)).toBeNull();
    });
  });

  it('loads the overview and shows proposals, active and withdrawn items, rejected proposals and the counts', () => {
    const { fixture, element, controller } = render();
    controller.expectOne('/api/memory').flush({
      items: [memoryItem(), memoryItem({ id: 'w', text: 'Old rule.', status: 'Withdrawn' })],
      candidates: [memoryCandidate(), memoryCandidate({ id: 'r', proposedText: 'Sign with full name.', status: 'Rejected' })],
      counts: { proposed: 4, kept: 1, rejected: 1, expired: 2 },
      countsByKind: kindCounts(),
    });
    fixture.detectChanges();

    const text = (selector: string) => Array.from(element.querySelectorAll(`${selector} .ratio-memory-text`)).map((node) => node.textContent?.trim());
    expect(text('#ratio-memory-waiting')).toEqual(['Keep answers short.']);
    expect(text('#ratio-memory-active')).toEqual(['Address customers formally.']);
    expect(text('#ratio-memory-withdrawn')).toEqual(['Old rule.']);
    expect(text('#ratio-memory-rejected')).toEqual(['Sign with full name.']);
    expect(element.querySelector('#ratio-memory-counts')?.textContent).toContain('ratio.memory.page.counts');
    expect(element.querySelector('#ratio-memory-empty')).toBeNull();
  });

  describe('share of kept proposals', () => {
    async function renderWithCounts(proposed: number, kept: number, rejected = proposed - kept) {
      const translate = TestBed.inject(TranslateService);
      translate.setTranslation('en', {
        'ratio.memory.page.kept-share': 'Kept {{percent}} % of the proposals',
        'ratio.memory.page.kept-share-none': 'No proposals yet',
      });
      await firstValueFrom(translate.use('en'));
      const { fixture, element, controller } = render();
      controller.expectOne('/api/memory').flush({ ...memoryOverview(), counts: { proposed, kept, rejected, expired: 0 } });
      fixture.detectChanges();
      return element.querySelector('#ratio-memory-kept-share')?.textContent?.trim();
    }

    it('shows kept divided by closed proposals as a rounded percentage', async () => {
      expect(await renderWithCounts(3, 1)).toBe('Kept 33 % of the proposals');
    });

    it('leaves proposals that still wait out of the share', async () => {
      expect(await renderWithCounts(6, 1, 1)).toBe('Kept 50 % of the proposals');
    });

    it('gives no share while every proposal still waits', async () => {
      expect(await renderWithCounts(3, 0, 0)).toBe('No proposals yet');
    });

    it('shows the full share when every proposal was kept', async () => {
      expect(await renderWithCounts(2, 2)).toBe('Kept 100 % of the proposals');
    });

    it('shows the empty text, not NaN or Infinity, while nothing was proposed', async () => {
      const text = await renderWithCounts(0, 0);

      expect(text).toBe('No proposals yet');
      expect(text).not.toMatch(/NaN|Infinity/);
    });
  });

  it('shows the kind labels and the keywords of a project and a decision', () => {
    const { fixture, element, controller } = render();
    controller.expectOne('/api/memory').flush(memoryOverview([anchoredItem()], [anchoredCandidate()]));
    fixture.detectChanges();

    expect(element.querySelector('#ratio-memory-waiting .note-title')?.textContent).toContain('ratio.memory.kind.project');
    expect(element.querySelector('#ratio-memory-waiting .ratio-memory-hint')?.textContent).toContain('Atlas, Ende März, end of March');
    expect(element.querySelector('#ratio-memory-active .note-title')?.textContent).toContain('ratio.memory.kind.decision');
    expect(element.querySelector('#ratio-memory-active .ratio-memory-hint')?.textContent).toContain('Hosting, Hetzner');
  });

  it('shows a full memory on a kind change of an item without the pointer to the memory page', () => {
    const { fixture, element, controller } = render();
    controller.expectOne('/api/memory').flush(memoryOverview([memoryItem()]));
    fixture.detectChanges();
    (element.querySelector('#ratio-memory-active .ratio-memory-change') as HTMLButtonElement).click();
    fixture.detectChanges();
    const kind = element.querySelector('#ratio-memory-active .ratio-memory-kind-choice') as HTMLSelectElement;
    kind.value = 'Preference';
    kind.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    (element.querySelector('#ratio-memory-active .ratio-memory-save') as HTMLButtonElement).click();
    controller.expectOne(`/api/memory/items/${ITEM_ID}`).flush({ code: 'MemoryFull' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();

    expect(element.querySelector('#ratio-memory-active .ratio-memory-error')?.textContent).toContain('ratio.memory.error.full-on-page');
  });

  describe('share of kept proposals per kind', () => {
    async function renderWithKinds(counts: Parameters<typeof kindCounts>[0]) {
      const translate = TestBed.inject(TranslateService);
      translate.setTranslation('en', {
        'ratio.memory.kind.preference': 'Preference',
        'ratio.memory.kind.rule': 'Rule',
        'ratio.memory.kind.project': 'Project',
        'ratio.memory.kind.decision': 'Decision',
        'ratio.memory.page.kept-share': 'Kept {{percent}} % of the proposals',
        'ratio.memory.page.kept-share-kind': '{{kind}}: {{percent}} % kept',
        'ratio.memory.page.kept-share-kind-none': '{{kind}}: No proposals yet',
        'ratio.memory.page.kept-share-none': 'No proposals yet',
      });
      await firstValueFrom(translate.use('en'));
      const { fixture, element, controller } = render();
      const byKind = kindCounts(counts);
      const total = (field: 'proposed' | 'kept' | 'rejected' | 'expired') => byKind.reduce((sum, entry) => sum + entry[field], 0);
      controller.expectOne('/api/memory').flush({
        ...memoryOverview(),
        counts: { proposed: total('proposed'), kept: total('kept'), rejected: total('rejected'), expired: total('expired') },
        countsByKind: byKind,
      });
      fixture.detectChanges();
      return Array.from(element.querySelectorAll('#ratio-memory-kept-share-kinds .ratio-memory-counts')).map((node) => node.textContent?.replace(/\s+/g, ' ').trim());
    }

    it('shows one line per kind with the rounded share and the empty text for a kind without proposals', async () => {
      const lines = await renderWithKinds({ Preference: { proposed: 5, kept: 1, expired: 2 }, Project: { proposed: 2, kept: 2, rejected: 0 }, Decision: { proposed: 4, kept: 1, rejected: 3 } });

      expect(lines).toEqual(['Preference: 33 % kept', 'Rule: No proposals yet', 'Project: 100 % kept', 'Decision: 25 % kept']);
    });

    it('names the block of the per-kind shares as a group', async () => {
      await renderWithKinds({ Preference: { proposed: 1, kept: 1 } });
      const block = document.querySelector('#ratio-memory-kept-share-kinds') as HTMLElement;

      expect(block.getAttribute('role')).toBe('group');
      expect(block.getAttribute('aria-label')).toBe('ratio.memory.page.kept-share-kinds-label');
    });

    it('shows one line, not four, while nothing was proposed, and never NaN', async () => {
      const lines = await renderWithKinds({});
      const element = document.querySelector('#ratio-memory-kept-share');

      expect(lines).toEqual([]);
      expect(document.querySelector('#ratio-memory-kept-share-kinds')).toBeNull();
      expect(element?.textContent?.trim()).toBe('No proposals yet');
      expect(document.body.textContent).not.toMatch(/NaN|Infinity/);
    });
  });

  describe('opened for one conversation', () => {
    const proposals = [
      memoryCandidate({ id: 'a', proposedText: 'From here.', conversationId: 'c1' }),
      memoryCandidate({ id: 'b', proposedText: 'From elsewhere.', conversationId: 'c2' }),
    ];

    function open(from: string) {
      TestBed.resetTestingModule();
      TestBed.configureTestingModule({ imports: [MemoryPageComponent], providers: [...ratioTestProviders(), provideRouter([])] });
      const fixture = TestBed.createComponent(MemoryPageComponent);
      fixture.componentRef.setInput('from', from);
      fixture.detectChanges();
      const controller = TestBed.inject(HttpTestingController);
      controller.expectOne('/api/memory/vectors').flush({ state: 'Ready', modelAvailable: true });
      controller.expectOne('/api/memory').flush(memoryOverview([memoryItem()], proposals));
      fixture.detectChanges();
      return { fixture, element: fixture.nativeElement as HTMLElement, controller };
    }

    it('shows only its waiting proposals, and everything again without the conversation', () => {
      const { fixture, element, controller } = open('c1');

      expect(Array.from(element.querySelectorAll('.ratio-memory-text')).map((node) => node.textContent?.trim())).toEqual(['From here.']);
      expect(element.querySelector('#ratio-memory-numbers, #ratio-weekly-reading, ratio-memory-guesses')).toBeNull();
      expect(element.querySelector('#ratio-memory-show-all')?.getAttribute('href')).toBe('/memory');

      fixture.componentRef.setInput('from', undefined);
      fixture.detectChanges();
      controller.expectOne('/api/memory/record').flush({ count: 0, keptDays: 400 });
      flushLongTurns(controller);

      expect(element.querySelector('#ratio-memory-show-all')).toBeNull();
      expect(element.querySelector('#ratio-memory-active')).not.toBeNull();
      expect(element.querySelectorAll('#ratio-memory-waiting ratio-memory-candidate-card').length).toBe(2);
    });

    it('says so when nothing of it waits', () => {
      const { element } = open('unknown');

      expect(element.querySelector('#ratio-memory-conversation-none')?.textContent).toContain('ratio.memory.page.conversation-none');
      expect(element.querySelector('#ratio-memory-show-all')).not.toBeNull();
      expect(element.querySelector('ratio-memory-candidate-card')).toBeNull();
    });
  });

  it('shows the kept share per number of proposals with the borders it was sent', async () => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', {
      'ratio.memory.page.dose-range': '{{min}} to {{max}} proposals',
      'ratio.memory.page.dose-from': '{{min}} or more proposals',
      'ratio.memory.page.kept-share-kind': '{{kind}}: {{percent}} % kept',
      'ratio.memory.page.kept-share-kind-none': '{{kind}}: none yet',
    });
    await firstValueFrom(translate.use('en'));
    const { fixture, element, controller } = render();
    controller.expectOne('/api/memory').flush({
      ...memoryOverview(),
      counts: { proposed: 7, kept: 2, rejected: 2, expired: 1 },
      countsByDose: [
        { dose: 'Few', min: 1, max: 2, proposed: 3, kept: 1, rejected: 1, expired: 0 },
        { dose: 'Normal', min: 3, max: 5, proposed: 4, kept: 1, rejected: 1, expired: 1 },
        { dose: 'Many', min: 6, max: null, proposed: 0, kept: 0, rejected: 0, expired: 0 },
      ],
    });
    fixture.detectChanges();

    const lines = Array.from(element.querySelectorAll('#ratio-memory-kept-share-doses .ratio-memory-counts')).map((node) => node.textContent?.replace(/\s+/g, ' ').trim());
    expect(lines).toEqual(['1 to 2 proposals: 50 % kept', '3 to 5 proposals: 33 % kept', '6 or more proposals: none yet']);
  });

  it('shows an expired candidate in the collapsed region with a delete button that deletes it and removes the card', () => {
    const { fixture, element, controller } = render();
    controller.expectOne('/api/memory').flush(
      memoryOverview([], [memoryCandidate({ id: 'r', proposedText: 'Sign with full name.', status: 'Rejected' })], [memoryCandidate({ status: 'Expired' })]),
    );
    fixture.detectChanges();

    const region = element.querySelector('#ratio-memory-rejected') as HTMLElement;
    const toggle = region.querySelector('kc-section-header button') as HTMLButtonElement;
    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    expect((region.querySelector('#ratio-memory-rejected-body') as HTMLElement).hidden).toBe(true);
    toggle.click();
    fixture.detectChanges();
    expect((region.querySelector('#ratio-memory-rejected-body') as HTMLElement).hidden).toBe(false);
    expect(region.querySelector('#ratio-memory-expired .ratio-memory-text')?.textContent).toContain('Keep answers short.');
    expect(element.querySelector('#ratio-memory-empty')).toBeNull();
    const remove = region.querySelector(`#ratio-memory-candidate-${CANDIDATE_ID} .ratio-memory-delete`) as HTMLButtonElement;
    expect(remove).not.toBeNull();

    remove.click();
    const request = controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}`);
    expect(request.request.method).toBe('DELETE');
    request.flush(memoryOverview());
    fixture.detectChanges();

    expect(element.querySelector(`#ratio-memory-candidate-${CANDIDATE_ID}`)).toBeNull();
    expect(element.querySelector('#ratio-memory-expired')).toBeNull();
  });

  it('shows the empty text when nothing is remembered', () => {
    const { fixture, element, controller } = render();
    controller.expectOne('/api/memory').flush(memoryOverview());
    fixture.detectChanges();

    expect(element.querySelector('#ratio-memory-empty')?.textContent).toContain('ratio.memory.page.empty');
  });

  it('takes the overview a card answered with', () => {
    const { fixture, element, controller } = render();
    controller.expectOne('/api/memory').flush(memoryOverview([], [memoryCandidate()]));
    fixture.detectChanges();

    (element.querySelector('#ratio-memory-waiting .ratio-memory-accept') as HTMLButtonElement).click();
    controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush(memoryOverview([memoryItem()]));
    fixture.detectChanges();

    expect(element.querySelector('#ratio-memory-waiting')).toBeNull();
    expect(element.querySelector('#ratio-memory-active .ratio-memory-text')?.textContent).toContain('Address customers formally.');
  });

  it('moves the card into the expired region after the replaced item changed meanwhile', () => {
    const { fixture, element, controller } = render();
    controller.expectOne('/api/memory').flush(memoryOverview([memoryItem()], [memoryCandidate({ replacesItemId: ITEM_ID, replacesText: 'Old text.' })]));
    fixture.detectChanges();

    (element.querySelector('#ratio-memory-waiting .ratio-memory-accept') as HTMLButtonElement).click();
    controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush({ code: 'ReplacedItemChanged' }, { status: 409, statusText: 'Conflict' });
    controller.expectOne('/api/memory').flush(
      memoryOverview([memoryItem({ text: 'Edited text.' })], [], [memoryCandidate({ replacesItemId: ITEM_ID, replacesText: 'Edited text.', status: 'Expired' })]),
    );
    fixture.detectChanges();

    expect(element.querySelector('#ratio-memory-waiting')).toBeNull();
    expect(element.querySelector('#ratio-memory-expired .ratio-memory-text')?.textContent).toContain('Keep answers short.');
  });

  it('shows the full-memory text without the pointer to the memory page when a proposal is refused because the memory is full', () => {
    const { fixture, element, controller } = render();
    controller.expectOne('/api/memory').flush(memoryOverview([], [memoryCandidate()]));
    fixture.detectChanges();

    (element.querySelector('#ratio-memory-waiting .ratio-memory-accept') as HTMLButtonElement).click();
    controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush({ code: 'MemoryFull' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();

    expect(element.querySelector('#ratio-memory-waiting .ratio-memory-error')?.textContent).toContain('ratio.memory.error.full-on-page');
  });

  it('cancels the first load when the page is destroyed while it is pending', () => {
    const { fixture, controller } = render();
    const request = controller.expectOne('/api/memory');

    fixture.destroy();

    expect(request.cancelled).toBe(true);
  });

  it('shows a failed load', () => {
    const { fixture, element, controller } = render();
    controller.expectOne('/api/memory').flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(element.querySelector('#ratio-memory-error')?.textContent).toContain('ratio.memory.error.failed');
  });

  it('folds the numbers away below the entries, so what applies stands high', () => {
    const { fixture, element, controller } = render();
    controller.expectOne('/api/memory').flush(memoryOverview([memoryItem()]));
    fixture.detectChanges();

    const numbers = element.querySelector('details#ratio-memory-numbers') as HTMLDetailsElement;
    expect(numbers.open).toBe(false);
    for (const id of ['#ratio-memory-counts', '#ratio-memory-kept-share']) {
      expect(numbers.querySelector(id)).not.toBeNull();
    }
    const active = element.querySelector('#ratio-memory-active') as HTMLElement;
    expect(active.compareDocumentPosition(numbers) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it('shows one sentence about what goes to the AI provider and keeps the full text folded', () => {
    const { fixture, element, controller } = render();
    controller.expectOne('/api/memory').flush(memoryOverview([memoryItem()]));
    fixture.detectChanges();

    const short = element.querySelector('.ratio-memory-send-all-short') as HTMLElement;
    const full = element.querySelector('.ratio-memory-send-all') as HTMLElement;
    const folded = full.closest('details') as HTMLDetailsElement;
    expect(short.textContent).toContain('ratio.memory.page.send-all-short');
    expect(short.closest('details')).toBeNull();
    expect(folded.open).toBe(false);
    expect(folded.querySelector('summary')?.textContent).toContain('ratio.memory.page.send-all-more');
    expect(full.textContent?.trim()).toBe('ratio.memory.page.send-all');
  });

  function yesOnAGuess() {
    const rendered = render(undefined, [memoryGuess()]);
    rendered.fixture.detectChanges();
    rendered.element.querySelector<HTMLButtonElement>('.ratio-guess-yes')!.click();
    const active = () => Array.from(rendered.element.querySelectorAll('#ratio-memory-active .ratio-memory-text')).map((node) => node.textContent?.trim());
    return { ...rendered, active };
  }

  it('keeps the overview that came with a yes when the first one arrives late', () => {
    const { fixture, controller, active } = yesOnAGuess();
    const first = controller.expectOne('/api/memory');

    controller.expectOne(`${GUESSES_URL}/${GUESS_ID}/yes`).flush(memoryOverview([memoryItem({ text: 'Kept now.' })]));
    controller.expectOne(LONG_TURNS_URL).flush(longTurnState());
    first.flush(memoryOverview());
    fixture.detectChanges();

    expect(active()).toEqual(['Kept now.']);
  });

  it('says after a yes to a proposal that something from the owner’s sentence was remembered, never the English text', () => {
    TestBed.inject(TranslateService).setTranslation('en', { 'ratio.memory.saved': 'Kept: {{text}}', 'ratio.memory.saved-from': 'From: {{text}}' });
    TestBed.inject(TranslateService).use('en');
    const { fixture, element, controller } = render();
    controller.expectOne('/api/memory').flush(memoryOverview([], [memoryCandidate()]));
    fixture.detectChanges();

    (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
    controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush(memoryOverview([memoryItem()]));
    fixture.detectChanges();

    expect(element.querySelector('#ratio-memory-saved')?.textContent?.trim()).toBe('From: Antworte immer kurz.');
  });

  it('says what a yes to a guess made, the newest item', () => {
    const { fixture, element, controller } = yesOnAGuess();
    TestBed.inject(TranslateService).setTranslation('en', { 'ratio.memory.saved': 'Kept: {{text}}' });
    TestBed.inject(TranslateService).use('en');
    controller.expectOne('/api/memory').flush(memoryOverview());

    controller.expectOne(`${GUESSES_URL}/${GUESS_ID}/yes`).flush(memoryOverview([memoryItem({ id: 'old', text: 'Older.' }), memoryItem({ text: 'Every year: taxes' })]));
    controller.expectOne(LONG_TURNS_URL).flush(longTurnState());
    fixture.detectChanges();

    expect(element.querySelector('#ratio-memory-saved')?.textContent?.trim()).toBe('Kept: Every year: taxes');
  });

  it('shows what a yes to a habit made, and its card and its switch from one read', () => {
    const fixture = TestBed.createComponent(MemoryPageComponent);
    fixture.detectChanges();
    const controller = TestBed.inject(HttpTestingController);
    controller.match('/api/memory/vectors').forEach((request) => request.flush({ state: 'Ready', modelAvailable: true }));
    controller.match('/api/memory/record').forEach((request) => request.flush({ count: 0, keptDays: 400 }));
    controller.expectOne('/api/memory').flush(memoryOverview());
    flushLongTurns(controller, [], [memoryHabit()]);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('#ratio-habit-switch')).not.toBeNull();

    element.querySelector<HTMLButtonElement>('.ratio-habit-yes')!.click();
    controller.expectOne(`${HABITS_URL}/${HABIT_ID}/yes`).flush(memoryOverview([memoryItem({ text: 'Gewährt 5 Prozent.' })]));
    controller.expectOne(HABITS_URL).flush(habitState());
    fixture.detectChanges();

    expect(element.querySelector('#ratio-memory-active')?.textContent).toContain('Gewährt 5 Prozent.');
    expect(element.querySelector('ratio-habit-card')).toBeNull();
  });

  it('reads the overview again when the yes meets a 404, for the answer may only have been lost', () => {
    const { fixture, controller, active } = yesOnAGuess();
    controller.expectOne('/api/memory').flush(memoryOverview());

    controller.expectOne(`${GUESSES_URL}/${GUESS_ID}/yes`).flush(null, { status: 404, statusText: 'Not Found' });
    controller.expectOne(GUESSES_URL).flush({ guesses: [] });
    controller.expectOne(LONG_TURNS_URL).flush(longTurnState());
    controller.expectOne('/api/memory').flush(memoryOverview([memoryItem({ text: 'Kept before.' })]));
    fixture.detectChanges();

    expect(active()).toEqual(['Kept before.']);
  });

  it('takes the error of a failed first load away when a later read arrives', () => {
    const { fixture, controller, active } = yesOnAGuess();
    controller.expectOne('/api/memory').flush(null, { status: 500, statusText: 'Server Error' });
    expect(fixture.componentInstance.errorKey()).not.toBeNull();

    controller.expectOne(`${GUESSES_URL}/${GUESS_ID}/yes`).flush(null, { status: 404, statusText: 'Not Found' });
    controller.expectOne(GUESSES_URL).flush({ guesses: [] });
    controller.expectOne(LONG_TURNS_URL).flush(longTurnState());
    controller.expectOne('/api/memory').flush(memoryOverview([memoryItem({ text: 'Kept before.' })]));
    fixture.detectChanges();

    expect(fixture.componentInstance.errorKey()).toBeNull();
    expect(active()).toEqual(['Kept before.']);
  });
});
