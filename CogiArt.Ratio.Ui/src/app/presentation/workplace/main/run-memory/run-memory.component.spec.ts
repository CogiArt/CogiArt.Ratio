// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The remembered line under a run says for each project or decision why it applied: by a word or by its meaning. The line and the
 * collecting card for a conversation's further proposals: their number, singular and plural, the way to the memory page, and when they are gone.
 */
import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { EMPTY_RUN_MEMORY } from '../../../../domain/constants/memory.constants';
import { MemoryCandidate } from '../../../../domain/models/memory/memory-candidate.interface';
import { RunMemory } from '../../../../domain/models/memory/run-memory.interface';
import { activeItem, memoryCandidate, memoryOverview } from '../../../../testing/memory-fixtures.testing';
import { ratioTestProviders } from '../../../../testing/ratio-test-providers.testing';
import { RunMemoryComponent } from './run-memory.component';

describe('RunMemoryComponent', () => {
  it('mentions the memory use only for what a keyword chose, not for what only went along', async () => {
    await TestBed.configureTestingModule({ imports: [RunMemoryComponent, TranslateModule.forRoot()] }).compileComponents();
    const fixture = TestBed.createComponent(RunMemoryComponent);
    const shown = (...kinds: ('Preference' | 'Rule' | 'Project')[]) => {
      fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, activeItems: kinds.map((kind, index) => activeItem({ id: `${index}`, kind, matchedKeywords: kind === 'Project' ? ['Atlas'] : [] })) });
      fixture.detectChanges();
      return (fixture.nativeElement as HTMLElement).querySelector('.ratio-run-memory-active') !== null;
    };

    expect(shown('Preference', 'Rule')).toBe(false);
    expect(shown('Preference', 'Project')).toBe(true);
  });

  it('points to About me under a suggested fact about the owner', async () => {
    await TestBed.configureTestingModule({ imports: [RunMemoryComponent, TranslateModule.forRoot()], providers: ratioTestProviders() }).compileComponents();
    const fixture = TestBed.createComponent(RunMemoryComponent);
    fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, offered: [memoryCandidate({ isFact: true })] });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('.ratio-run-memory-about-me')?.textContent).toContain('ratio.memory.about-me-hint');
  });

  it('asks once for one sentence and shows what a fact in it is remembered as; two sentences stay two questions', async () => {
    await TestBed.configureTestingModule({ imports: [RunMemoryComponent, TranslateModule.forRoot()], providers: ratioTestProviders() }).compileComponents();
    const fixture = TestBed.createComponent(RunMemoryComponent);
    const element = fixture.nativeElement as HTMLElement;
    const http = TestBed.inject(HttpTestingController);
    const sameSentence = [memoryCandidate({ id: 'one' }), memoryCandidate({ id: 'two', isFact: true, proposedText: 'The owner likes it short.' })];
    fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, offered: [...sameSentence, memoryCandidate({ id: 'three', originQuote: 'Etwas anderes.' })] });
    fixture.detectChanges();

    const cards = () => element.querySelectorAll('ratio-memory-candidate-card');
    expect(cards().length).toBe(2);
    expect(cards()[0].querySelectorAll('.ratio-memory-original').length).toBe(1);
    expect(cards()[0].querySelectorAll('.ratio-memory-stored-as').length).toBe(1);
    expect(cards()[1].querySelector('.ratio-memory-stored-as')).toBeNull();

    (cards()[0].querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
    http.expectOne('/api/memory/candidates/one/decision').flush(memoryOverview());
    const second = http.expectOne('/api/memory/candidates/two/decision');
    expect(second.request.body).toEqual({ decision: 'Accept', text: null });
    second.flush(memoryOverview());
    fixture.detectChanges();

    expect(cards().length).toBe(1);
    expect(cards()[0].textContent).toContain('Etwas anderes.');
    expect(element.querySelectorAll('.ratio-run-memory-saved').length).toBe(2);
    http.verify();
  });

  it.each([
    ['.ratio-memory-accept', '.ratio-run-memory-saved'],
    ['.ratio-memory-reject', '.ratio-run-memory-declined'],
  ])('moves the focus from %s to the line that stands for the card', async (button, line) => {
    await TestBed.configureTestingModule({ imports: [RunMemoryComponent, TranslateModule.forRoot()], providers: ratioTestProviders() }).compileComponents();
    const fixture = TestBed.createComponent(RunMemoryComponent);
    const element = fixture.nativeElement as HTMLElement;
    document.body.appendChild(element);
    fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, offered: [memoryCandidate({ id: 'one' })] });
    fixture.detectChanges();

    element.querySelector<HTMLButtonElement>(button)!.focus();
    element.querySelector<HTMLButtonElement>(button)!.click();
    TestBed.inject(HttpTestingController).expectOne('/api/memory/candidates/one/decision').flush(memoryOverview());
    fixture.detectChanges();
    await fixture.whenStable();

    expect(document.activeElement).toBe(element.querySelector(line));
    element.remove();
  });

  it('leaves the focus where the owner has put it meanwhile', async () => {
    await TestBed.configureTestingModule({ imports: [RunMemoryComponent, TranslateModule.forRoot()], providers: ratioTestProviders() }).compileComponents();
    const fixture = TestBed.createComponent(RunMemoryComponent);
    const element = fixture.nativeElement as HTMLElement;
    const elsewhere = document.createElement('input');
    document.body.append(element, elsewhere);
    fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, offered: [memoryCandidate({ id: 'one' })] });
    fixture.detectChanges();

    element.querySelector<HTMLButtonElement>('.ratio-memory-accept')!.click();
    elsewhere.focus();
    TestBed.inject(HttpTestingController).expectOne('/api/memory/candidates/one/decision').flush(memoryOverview());
    fixture.detectChanges();
    await fixture.whenStable();

    expect(document.activeElement).toBe(elsewhere);
    element.remove();
    elsewhere.remove();
  });

  it('keeps the refusal on the card when the run is read again without the part already kept, and on no other card', async () => {
    await TestBed.configureTestingModule({ imports: [RunMemoryComponent, TranslateModule.forRoot()], providers: ratioTestProviders() }).compileComponents();
    const fixture = TestBed.createComponent(RunMemoryComponent);
    const element = fixture.nativeElement as HTMLElement;
    const http = TestBed.inject(HttpTestingController);
    const read = (...offered: MemoryCandidate[]) => {
      fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, offered });
      fixture.detectChanges();
    };
    const errors = () => [...element.querySelectorAll('.ratio-memory-error')].map((line) => line.textContent?.trim());
    const second = memoryCandidate({ id: 'two', isFact: true, proposedText: 'The owner likes it short.' });
    const other = memoryCandidate({ id: 'three', originQuote: 'Etwas anderes.' });
    read(memoryCandidate({ id: 'one' }), second, other);

    (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
    http.expectOne('/api/memory/candidates/one/decision').flush(memoryOverview());
    http.expectOne('/api/memory/candidates/two/decision').flush({ code: 'MemoryFull' }, { status: 409, statusText: 'Conflict' });
    read(second, other);

    expect(errors()).toEqual(['ratio.memory.error.full']);

    read(other);

    expect(errors()).toEqual([]);
    http.verify();
  });

  it('keeps showing what is remembered when a later part of the sentence fails and the owner then says no', async () => {
    await TestBed.configureTestingModule({ imports: [RunMemoryComponent, TranslateModule.forRoot()], providers: ratioTestProviders() }).compileComponents();
    TestBed.inject(TranslateService).setTranslation('en', { 'ratio.memory.saved': 'Kept: {{text}}', 'ratio.memory.saved-from': 'From: {{text}}', 'ratio.memory.stored-as': 'As: {{text}}' });
    TestBed.inject(TranslateService).use('en');
    const fixture = TestBed.createComponent(RunMemoryComponent);
    const element = fixture.nativeElement as HTMLElement;
    const http = TestBed.inject(HttpTestingController);
    const click = (button: string) => (element.querySelector(button) as HTMLButtonElement).click();
    const lines = (css: string) => [...element.querySelectorAll(css)].map((line) => line.textContent?.trim());
    const offered = [memoryCandidate({ id: 'one' }), memoryCandidate({ id: 'two', isFact: true, proposedText: 'The owner likes it short.' })];
    fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, offered });
    fixture.detectChanges();

    click('.ratio-memory-accept');
    http.expectOne('/api/memory/candidates/one/decision').flush(memoryOverview());
    http.expectOne('/api/memory/candidates/two/decision').error(new ProgressEvent('error'));
    fixture.detectChanges();
    expect(lines('.ratio-run-memory-saved')).toEqual(['From: Antworte immer kurz.']);
    expect(lines('.ratio-memory-stored-as')).toEqual(['As: The owner likes it short.']);

    click('.ratio-memory-reject');
    http.expectOne('/api/memory/candidates/two/decision').flush(memoryOverview());
    fixture.detectChanges();
    expect(lines('.ratio-run-memory-saved')).toEqual(['From: Antworte immer kurz.']);
    expect(element.querySelector('ratio-memory-candidate-card')).toBeNull();
    http.verify();
  });

  it.each([
    ['a fact and a rule', { isFact: true, proposedText: 'The owner likes it short.' }, ['From: Antworte immer kurz.', 'Kept: The owner likes it short.']],
    ['two rules', { kind: 'Rule' as const, proposedText: 'Answer briefly.' }, ['From: Antworte immer kurz.']],
  ])('says after a yes to one sentence holding %s what was remembered', async (_name, second, expected) => {
    await TestBed.configureTestingModule({ imports: [RunMemoryComponent, TranslateModule.forRoot()], providers: ratioTestProviders() }).compileComponents();
    TestBed.inject(TranslateService).setTranslation('en', { 'ratio.memory.saved': 'Kept: {{text}}', 'ratio.memory.saved-from': 'From: {{text}}' });
    TestBed.inject(TranslateService).use('en');
    const fixture = TestBed.createComponent(RunMemoryComponent);
    const element = fixture.nativeElement as HTMLElement;
    const http = TestBed.inject(HttpTestingController);
    fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, offered: [memoryCandidate({ id: 'one' }), memoryCandidate({ id: 'two', ...second })] });
    fixture.detectChanges();

    (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
    http.expectOne('/api/memory/candidates/one/decision').flush(memoryOverview());
    http.expectOne('/api/memory/candidates/two/decision').flush(memoryOverview());
    fixture.detectChanges();

    expect([...element.querySelectorAll('.ratio-run-memory-saved')].map((line) => line.textContent?.trim())).toEqual(expected);
    http.verify();
  });

  it('counts only what a keyword or the meaning chose as used, and shows no line without one', async () => {
    await TestBed.configureTestingModule({ imports: [RunMemoryComponent, TranslateModule.forRoot()], providers: ratioTestProviders() }).compileComponents();
    const fixture = TestBed.createComponent(RunMemoryComponent);
    const element = fixture.nativeElement as HTMLElement;
    const sentAlong = [activeItem({ id: 'rule', kind: 'Rule' }), activeItem({ id: 'along', kind: 'Project' }), activeItem({ id: 'fact', isFact: true })];
    fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, activeItems: sentAlong });
    fixture.detectChanges();
    expect(element.querySelector('.ratio-run-memory-active')).toBeNull();

    fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, activeItems: [...sentAlong, activeItem({ id: 'word', kind: 'Project', matchedKeywords: ['Atlas'] })] });
    fixture.detectChanges();
    expect(element.querySelectorAll('.ratio-run-memory-active li').length).toBe(1);
  });

  it('says that the model made a search sentence, only when it did', async () => {
    await TestBed.configureTestingModule({ imports: [RunMemoryComponent, TranslateModule.forRoot()], providers: ratioTestProviders() }).compileComponents();
    const fixture = TestBed.createComponent(RunMemoryComponent);
    const element = fixture.nativeElement as HTMLElement;
    const line = () => element.querySelector('.ratio-run-memory-search-sentence');

    fixture.componentRef.setInput('memory', EMPTY_RUN_MEMORY);
    fixture.detectChanges();
    expect(line()).toBeNull();

    fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, searchSentenceUsed: false });
    fixture.detectChanges();
    expect(line()).toBeNull();

    fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, searchSentenceUsed: true });
    fixture.detectChanges();
    expect(line()?.textContent).toContain('ratio.memory.search-sentence');
  });

  it('names the word or the meaning that chose an item', async () => {
    await TestBed.configureTestingModule({ imports: [RunMemoryComponent, TranslateModule.forRoot()] }).compileComponents();
    const fixture = TestBed.createComponent(RunMemoryComponent);
    fixture.componentRef.setInput('memory', {
      ...EMPTY_RUN_MEMORY,
      activeItems: [
        activeItem({ id: 'word', kind: 'Project', matchedKeywords: ['Atlas'] }),
        activeItem({ id: 'meaning', kind: 'Decision', byMeaning: true }),
      ],
    });

    fixture.detectChanges();
    await fixture.whenStable();

    const groups = [...(fixture.nativeElement as HTMLElement).querySelectorAll('.ratio-run-memory-active')];
    expect(groups.map((group) => group.querySelector('summary')?.textContent)).toEqual(['ratio.memory.active-in-run-one', 'ratio.memory.offered-in-run-one']);
    expect(groups.map((group) => group.querySelectorAll('li').length)).toEqual([1, 1]);
    expect(groups[0].textContent).toContain('ratio.memory.keywords.matched Atlas');
    expect(groups[1].textContent).not.toContain('ratio.memory.keywords.matched');
  });

  describe('further proposals of the conversation', () => {
    async function render(memory: Partial<RunMemory>, inputs: Record<string, unknown> = {}) {
      await TestBed.configureTestingModule({
        imports: [RunMemoryComponent, TranslateModule.forRoot()],
        providers: [...ratioTestProviders(), provideRouter([])],
      }).compileComponents();
      const fixture = TestBed.createComponent(RunMemoryComponent);
      fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, state: 'Done', ...memory });
      fixture.componentRef.setInput('conversationId', 'c1');
      Object.entries(inputs).forEach(([name, value]) => fixture.componentRef.setInput(name, value));
      fixture.detectChanges();
      return { fixture, element: fixture.nativeElement as HTMLElement };
    }

    it.each([
      { dose: 'Normal', doseCount: 1, text: 'ratio.memory.dose.more-one', link: 'ratio.memory.dose.more-open', card: false },
      { dose: 'Normal', doseCount: 3, text: 'ratio.memory.dose.more', link: 'ratio.memory.dose.more-open', card: false },
      { dose: 'Many', doseCount: 1, text: 'ratio.memory.dose.collect-one', link: 'ratio.memory.dose.collect-open', card: true },
      { dose: 'Many', doseCount: 6, text: 'ratio.memory.dose.collect', link: 'ratio.memory.dose.collect-open', card: true },
    ] as const)('says $text for $doseCount of a $dose conversation and leads to its list', async ({ dose, doseCount, text, link, card }) => {
      const { element } = await render({ dose, doseCount });

      expect(element.textContent).toContain(text);
      expect(element.querySelector('.ratio-run-memory-collect') !== null).toBe(card);
      const anchor = element.querySelector('a.ratio-run-memory-open') as HTMLAnchorElement;
      expect(anchor.textContent?.trim()).toBe(link);
      expect(anchor.getAttribute('href')).toBe('/memory?from=c1');
    });

    it.each([
      { memory: { dose: 'Many', doseCount: 0 }, inputs: {} },
      { memory: { dose: 'Normal', doseCount: 2 }, inputs: { showDose: false } },
      { memory: { dose: null, doseCount: 0 }, inputs: {} },
    ] as const)('shows nothing for $memory with $inputs', async ({ memory, inputs }) => {
      const { element } = await render(memory, inputs);

      expect(element.textContent).not.toContain('ratio.memory.dose');
    });

    it.each([
      { dose: 'Many', doseCount: 6, text: 'ratio.memory.dose.collect-place' },
      { dose: 'Many', doseCount: 1, text: 'ratio.memory.dose.collect-place-one' },
      { dose: 'Normal', doseCount: 3, text: 'ratio.memory.dose.more-place' },
      { dose: 'Normal', doseCount: 1, text: 'ratio.memory.dose.more-place-one' },
    ] as const)('names the page with $text where it cannot be opened', async ({ dose, doseCount, text }) => {
      const { element } = await render({ dose, doseCount }, { linkable: false });

      expect(element.querySelector('.ratio-run-memory-notice')?.textContent?.trim()).toBe(text);
      expect(element.querySelector('a')).toBeNull();
    });
  });

  it('asks after a changed draft only under the newest run, and says after the yes what holds and where to take it back', async () => {
    await TestBed.configureTestingModule({ imports: [RunMemoryComponent, TranslateModule.forRoot()], providers: [...ratioTestProviders(), provideRouter([])] }).compileComponents();
    const fixture = TestBed.createComponent(RunMemoryComponent);
    const element = fixture.nativeElement as HTMLElement;
    const http = TestBed.inject(HttpTestingController);
    let refreshed = 0;
    fixture.componentInstance.refresh.subscribe(() => refreshed++);
    fixture.componentRef.setInput('memory', { ...EMPTY_RUN_MEMORY, correction: { words: 'Ohne Gruss.', template: null } });
    fixture.componentRef.setInput('runId', 'run');
    fixture.detectChanges();
    expect(element.querySelector('ratio-correction-card')).toBeNull();

    fixture.componentRef.setInput('newest', true);
    fixture.detectChanges();
    http.expectOne('/api/memory').flush(memoryOverview());
    (element.querySelector('.ratio-correction-yes') as HTMLButtonElement).click();
    http.expectOne('/api/memory/corrections/run').flush(memoryOverview());
    fixture.detectChanges();

    expect(element.querySelector('ratio-correction-card')).toBeNull();
    expect(element.querySelector('.ratio-run-memory-holds')?.textContent).toContain('ratio.correction.holds');
    expect(element.querySelector('.ratio-run-memory-holds-open')).not.toBeNull();
    expect(refreshed).toBe(1);

    fixture.componentRef.setInput('linkable', false);
    fixture.detectChanges();
    expect(element.querySelector('.ratio-run-memory-holds-open')).toBeNull();
    expect(element.textContent).toContain('ratio.correction.where');
    http.verify();
  });
});
