// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { KcUnsavedInputService } from '@cogiart/common/core';
import { firstValueFrom } from 'rxjs';
import { MemoryService } from '../../../../application/memory/memory.service';
import { ReloadHeldWorkService } from '../../../../application/shell/reload-held-work.service';
import { MemoryOverview } from '../../../../domain/models/memory/memory-overview.interface';
import { anchoredCandidate, CANDIDATE_ID, ITEM_ID, memoryCandidate, memoryItem, memoryOverview } from '../../../../testing/memory-fixtures.testing';
import { ratioTestProviders } from '../../../../testing/ratio-test-providers.testing';
import { MemoryCandidateCardComponent } from './memory-candidate-card.component';
import { typeInto } from '../../../../testing/typing.testing';

describe('MemoryCandidateCardComponent', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [MemoryCandidateCardComponent], providers: ratioTestProviders() });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function render(candidate = memoryCandidate(), onPage = true) {
    const fixture = TestBed.createComponent(MemoryCandidateCardComponent);
    fixture.componentRef.setInput('candidate', candidate);
    fixture.componentRef.setInput('onPage', onPage);
    const changed: MemoryOverview[] = [];
    fixture.componentInstance.changed.subscribe((overview) => changed.push(overview));
    fixture.detectChanges();
    const reloaded: MemoryOverview[] = [];
    fixture.componentInstance.reloaded.subscribe((overview) => reloaded.push(overview));
    return { fixture, element: fixture.nativeElement as HTMLElement, changed, reloaded };
  }

  describe('words that are typed and not saved', () => {
    const unsaved = () => TestBed.inject(KcUnsavedInputService).state();
    const lostByReload = () => TestBed.inject(ReloadHeldWorkService).holds();

    /** Opens the editor of a proposed entry, types keywords and chooses another kind and back, which draws the field anew. */
    function typeAndSwitch(onPage: boolean) {
      const { fixture, element } = render(anchoredCandidate(), onPage);
      const choose = (kind: string): void => {
        const select = element.querySelector('.ratio-memory-kind-choice') as HTMLSelectElement;
        select.value = kind;
        select.dispatchEvent(new Event('change'));
        fixture.detectChanges();
      };
      fixture.componentInstance.openEdit();
      fixture.detectChanges();
      expect([unsaved(), lostByReload()]).toEqual([null, false]);
      typeInto(element.querySelector('.ratio-memory-keywords') as HTMLTextAreaElement, 'Invented');
      choose('Preference');
      choose('Project');
      return { fixture, element };
    }

    it('are reported on the page until the editor closes', () => {
      const { fixture } = typeAndSwitch(true);
      expect(unsaved()).toBe('input');

      fixture.componentInstance.closeEdit();
      expect(unsaved()).toBeNull();
    });

    it('count under a run for a reload only, because the main page stays when another page opens', () => {
      const { fixture } = typeAndSwitch(false);
      expect([unsaved(), lostByReload()]).toEqual([null, true]);

      fixture.destroy();
      expect(lostByReload()).toBe(false);
    });
  });

  describe('a proposed fact about the owner', () => {
    const sentence = 'Ich bin Gärtner und koche gern.';
    const fact = (proposedText = 'Kocht gern') => memoryCandidate({ isFact: true, proposedText, originQuote: sentence });

    it('leads with the proposed text on the page and keeps the sentence in the folded part', () => {
      const { element } = render(fact());

      expect(element.querySelector('.ratio-memory-original')?.textContent?.trim()).toBe('Kocht gern');
      expect(element.querySelector('details .ratio-memory-version .ratio-memory-quote')?.textContent?.trim()).toBe(sentence);
      expect(element.querySelector('.ratio-memory-card')?.getAttribute('aria-label')).toBe('Kocht gern');
    });

    it('keeps the sentence large while the text is still to be written', () => {
      const { element } = render(fact(''));

      expect(element.querySelector('.ratio-memory-original')?.textContent).toContain(sentence);
    });

    it('keeps the sentence alone under a run', () => {
      const { element } = render(fact(), false);

      expect(element.querySelector('.ratio-memory-original')?.textContent).toBe(sentence);
    });
  });

  // The paragraph keeps its white space, so a blank from the template would show as an indent of the first line.
  it('starts the quote under a run without a blank', () => {
    const candidate = memoryCandidate();
    const { element } = render(candidate, false);

    expect(element.querySelector('.ratio-memory-original')?.textContent).toBe(candidate.originQuote);
  });

  it('says by the quote that a waiting proposal comes from a heard sentence, only on the page', () => {
    const line = (element: HTMLElement) => element.querySelector('.ratio-memory-original + .ratio-memory-heard')?.textContent?.trim();

    expect(line(render(memoryCandidate({ heard: true })).element)).toBe('ratio.memory.heard-quote');
    expect(line(render(memoryCandidate({ heard: false })).element)).toBeUndefined();
    expect(line(render(memoryCandidate()).element)).toBeUndefined();
    expect(line(render(memoryCandidate({ heard: true }), false).element)).toBeUndefined();
    expect(line(render(memoryCandidate({ heard: true, status: 'Rejected' })).element)).toBeUndefined();
  });

  it('shows on the page the day the sentence was said, since a waiting card can be weeks old', () => {
    TestBed.inject(TranslateService).setTranslation('en', { 'ratio.memory.said': 'Said on {{date}}' }, true);
    TestBed.inject(TranslateService).use('en');

    expect(render(memoryCandidate({ createdUtc: '2026-12-19T10:00:00Z' })).element.querySelector('.ratio-memory-dates')?.textContent).toMatch(/^Said on .*2026$/);
    expect(render(memoryCandidate(), false).element.querySelector('.ratio-memory-dates')).toBeNull();
  });

  const note = (element: HTMLElement) => element.querySelector('.ratio-memory-goes-along')?.textContent?.trim();

  it('says on every proposal card under a run that it can go to the AI provider, not on the page', () => {
    expect(note(render(memoryCandidate(), false).element)).toBe('ratio.memory.goes-along');
    expect(note(render(memoryCandidate({ kind: 'Rule' }), false).element)).toBe('ratio.memory.goes-along');
    expect(note(render(memoryCandidate({ origin: 'PastedByCommand' }), false).element)).toBe('ratio.memory.goes-along');
    expect(render(memoryCandidate()).element.querySelector('.ratio-memory-goes-along')).toBeNull();
    expect(render(anchoredCandidate()).element.querySelector('.ratio-memory-goes-along')).toBeNull();
  });

  it('says for a project or decision that the sentence goes along too, also when it is only a further part of the card', () => {
    expect(note(render(anchoredCandidate({ kind: 'Project' }), false).element)).toBe('ratio.memory.goes-along-quote');
    expect(note(render(anchoredCandidate({ kind: 'Decision' }), false).element)).toBe('ratio.memory.goes-along-quote');

    const mixed = render(memoryCandidate(), false);
    mixed.fixture.componentRef.setInput('alongside', [anchoredCandidate({ id: 'two' })]);
    mixed.fixture.detectChanges();

    expect(note(mixed.element)).toBe('ratio.memory.goes-along-quote');
  });

  it('follows the kind the owner chooses while writing', () => {
    const rendered = render(anchoredCandidate({ keywords: [] }), false);
    (rendered.element.querySelector('.ratio-memory-change') as HTMLButtonElement).click();
    rendered.fixture.detectChanges();
    const kind = rendered.element.querySelector('.ratio-memory-kind-choice') as HTMLSelectElement;
    kind.value = 'Rule';
    kind.dispatchEvent(new Event('change'));
    rendered.fixture.detectChanges();

    expect(note(rendered.element)).toBe('ratio.memory.goes-along');
  });

  it('never shows the English text of anything but a fact, also when the card holds several parts', () => {
    const rendered = render(memoryCandidate(), false);
    rendered.fixture.componentRef.setInput('alongside', [memoryCandidate({ id: 'two' }), memoryCandidate({ id: 'three', isFact: true })]);
    rendered.fixture.detectChanges();

    expect(rendered.element.querySelectorAll('.ratio-memory-stored-as').length).toBe(1);
  });

  it('shows under a run, small, what a fact about the owner is stored as', () => {
    const fact = render(memoryCandidate({ isFact: true }), false);
    expect(fact.element.querySelector('.ratio-memory-stored-as')?.textContent).toContain('ratio.memory.stored-as');
    expect(render(memoryCandidate(), false).element.querySelector('.ratio-memory-stored-as')).toBeNull();
  });

  it('hands on what is remembered after a yes', () => {
    const rendered = render(memoryCandidate(), false);
    const kept: unknown[] = [];
    rendered.fixture.componentInstance.kept.subscribe((line) => kept.push(line));
    (rendered.element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
    TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush(memoryOverview());

    expect(kept).toEqual([{ text: 'Antworte immer kurz.', fromSentence: true }]);
  });

  it.each([
    ['a fact about the owner', { isFact: true }],
    ['pasted text', { origin: 'PastedByCommand' as const }],
  ])('hands on the stored text of %s after a yes', (_name, changes) => {
    const rendered = render(memoryCandidate(changes), false);
    const kept: unknown[] = [];
    rendered.fixture.componentInstance.kept.subscribe((line) => kept.push(line));
    (rendered.element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
    TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush(memoryOverview());

    expect(kept).toEqual([{ text: 'Keep answers short.', fromSentence: false }]);
  });

  it.each([
    ['as written when the owner edited it', 'Kurz bitte.', { text: 'Kurz bitte.', fromSentence: false }],
    ['as the sentence when the owner left the text as it was', null, { text: 'Antworte immer kurz.', fromSentence: true }],
  ])('hands on a saved text %s', (_name, typed, line) => {
    const rendered = render(memoryCandidate(), true);
    const kept: unknown[] = [];
    rendered.fixture.componentInstance.kept.subscribe((value) => kept.push(value));
    (rendered.element.querySelector('.ratio-memory-change') as HTMLButtonElement).click();
    rendered.fixture.detectChanges();
    if (typed) typeInto(rendered.element.querySelector('.ratio-memory-edit') as HTMLTextAreaElement, typed);
    rendered.fixture.detectChanges();
    (rendered.element.querySelector('.ratio-memory-save') as HTMLButtonElement).click();
    TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush(memoryOverview());

    expect(kept).toEqual([line]);
  });

  it('says no to every part of the sentence, and after a lost connection only to what the server has not taken', () => {
    const rendered = render(memoryCandidate(), false);
    rendered.fixture.componentRef.setInput('alongside', [memoryCandidate({ id: 'two', isFact: true })]);
    rendered.fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const no = () => (rendered.element.querySelector('.ratio-memory-reject') as HTMLButtonElement).click();

    no();
    http.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush(memoryOverview());
    http.expectOne('/api/memory/candidates/two/decision').error(new ProgressEvent('error'));
    rendered.fixture.detectChanges();
    expect(rendered.changed.length).toBe(0);

    no();
    const again = http.expectOne('/api/memory/candidates/two/decision');
    expect(again.request.body).toEqual({ decision: 'Reject', text: null });
    again.flush(memoryOverview());
    expect(rendered.changed.length).toBe(1);
  });

  it('says on the card of a fact about the owner, which may come from a command, that it can go along with every message', () => {
    const fact = render(memoryCandidate({ isFact: true }), false);
    expect(fact.element.querySelector('.ratio-memory-goes-along')?.textContent).toContain('ratio.memory.goes-along');
  });

  it('says in the editor of a fact that it is proposed in the language of the owner, not in English', () => {
    const rendered = render(memoryCandidate({ isFact: true }));
    (rendered.element.querySelector('.ratio-memory-change') as HTMLButtonElement).click();
    rendered.fixture.detectChanges();

    expect(rendered.element.textContent).toContain('ratio.memory.text-hint-fact');
  });

  it('shows the English text and the owner original sentence beside it', () => {
    const { element } = render();

    expect(element.querySelector('.ratio-memory-text')?.textContent).toContain('Keep answers short.');
    expect(element.querySelector('.ratio-memory-original')?.textContent).toContain('Antworte immer kurz.');
    expect(element.textContent).toContain('ratio.memory.kind.preference');
  });

  const replacing = (changes = {}) =>
    memoryCandidate({ replacesItemId: ITEM_ID, replacesText: 'Address customers formally.', replacesQuote: 'Kunden per Sie.', ...changes });
  const labels = (element: HTMLElement) => Array.from(element.querySelectorAll('button')).map((button) => button.textContent?.trim());
  const tap = (element: HTMLElement, selector: string) => (element.querySelector(selector) as HTMLButtonElement).click();
  const decisionUrl = `/api/memory/candidates/${CANDIDATE_ID}/decision`;

  it('asks on the page whether only the new one holds and shows the text of the earlier entry, and nothing without one', () => {
    const { element } = render(replacing());
    const question = element.querySelector('.ratio-memory-replaces') as HTMLElement;

    expect(question.textContent).toContain('ratio.memory.replace.entry');
    expect(question.textContent).toContain('Address customers formally.');
    expect(question.textContent).toContain('ratio.memory.replace.question-short');
    expect(labels(element)).toEqual(['ratio.memory.replace.only-new', 'ratio.memory.replace.keep-both', 'ratio.memory.change', 'ratio.memory.replace.not-new']);
    expect(render().element.querySelector('.ratio-memory-replaces')).toBeNull();
  });

  it('shows the entry as the card was read, not as an older overview had it, and does not revive a gone one', () => {
    TestBed.inject(MemoryService).counted(memoryOverview([memoryItem()]));

    const fresh = render(replacing({ replacesText: 'Address customers by first name.' })).element;
    const gone = render(replacing({ replacesText: null, replacesQuote: null })).element;

    expect(fresh.querySelector('.ratio-memory-replaces')?.textContent).toContain('Address customers by first name.');
    expect(gone.querySelector('.ratio-memory-replaces, .ratio-memory-keep-both')).toBeNull();
    tap(gone, '.ratio-memory-accept');
    const request = TestBed.inject(HttpTestingController).expectOne(decisionUrl);
    expect(request.request.body).toEqual({ decision: 'Accept', text: null, keepBoth: true });
    request.flush(memoryOverview());
  });

  it.each(['Rejected', 'Expired'] as const)('does not ask on a %s card', (status) => {
    const { element } = render(replacing({ status }));

    expect(element.querySelector('.ratio-memory-replaces')).toBeNull();
    expect(labels(element)).toEqual(['ratio.memory.delete']);
  });

  it('asks no more when the earlier entry is gone, and then withdraws nothing', () => {
    const { element } = render(replacing({ replacesText: null, replacesQuote: null }));
    expect(element.querySelector('.ratio-memory-replaces')).toBeNull();
    expect(labels(element)).toEqual(['ratio.memory.accept', 'ratio.memory.change', 'ratio.memory.reject']);

    tap(element, '.ratio-memory-accept');

    const request = TestBed.inject(HttpTestingController).expectOne(decisionUrl);
    expect(request.request.body).toEqual({ decision: 'Accept', text: null, keepBoth: true });
    request.flush(memoryOverview());
  });

  it('saves the text of a card whose earlier entry is gone without withdrawing anything', () => {
    const { element, fixture } = render(replacing({ replacesText: null, replacesQuote: null }));
    tap(element, '.ratio-memory-change');
    fixture.detectChanges();

    expect(labels(element)).toEqual(['ratio.memory.save', 'ratio.memory.cancel-edit']);
    tap(element, '.ratio-memory-save');

    const request = TestBed.inject(HttpTestingController).expectOne(decisionUrl);
    expect(request.request.body).toMatchObject({ decision: 'Change', keepBoth: true });
    request.flush(memoryOverview());
  });

  it.each([
    ['.ratio-memory-save', false],
    ['.ratio-memory-save-both', true],
  ])('offers in the editor of an asking card both answers instead of Save: %s', (selector, keepBoth) => {
    const { element, fixture } = render(replacing());
    tap(element, '.ratio-memory-change');
    fixture.detectChanges();

    expect(labels(element)).toEqual(['ratio.memory.replace.only-new', 'ratio.memory.replace.keep-both', 'ratio.memory.cancel-edit']);
    tap(element, selector);

    const request = TestBed.inject(HttpTestingController).expectOne(decisionUrl);
    expect(request.request.body).toEqual({ decision: 'Change', text: 'Keep answers short.', kind: 'Preference', textKind: 'Speech', ...(keepBoth ? { keepBoth } : {}) });
    request.flush(memoryOverview());
  });

  it('asks under a run with the earlier sentence and three buttons, without the model version', () => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', { 'ratio.memory.replace.question': 'You said: «{{earlier}}» Only the new one?', 'ratio.memory.replace.entry': 'Earlier entry:' }, true);
    translate.use('en');
    const { element } = render(replacing({ keywords: ['Atlas'] }), false);

    const lines = Array.from(element.querySelectorAll('.ratio-memory-replaces p')).map((line) => line.textContent?.replace(/\s+/g, ' ').trim());
    expect(lines).toEqual(['Earlier entry: Address customers formally.', 'You said: «Kunden per Sie.» Only the new one?']);
    expect(element.textContent).not.toContain('Keep answers short.');
    expect(labels(element)).toEqual(['ratio.memory.replace.only-new', 'ratio.memory.replace.keep-both', 'ratio.memory.replace.not-new']);
  });

  it('leaves a card without a replacement as it was', () => {
    const { element, fixture } = render(memoryCandidate(), false);

    expect(labels(element)).toEqual(['ratio.memory.yes', 'ratio.memory.no']);
    expect(element.querySelector('.ratio-memory-replaces, .ratio-memory-keep-both')).toBeNull();
    tap(element, '.ratio-memory-accept');
    const request = TestBed.inject(HttpTestingController).expectOne(decisionUrl);
    expect(request.request.body).toEqual({ decision: 'Accept', text: null });
    request.flush(memoryOverview());
    fixture.detectChanges();
  });

  it.each([
    ['.ratio-memory-accept', { decision: 'Accept', text: null }, 1, 0],
    ['.ratio-memory-keep-both', { decision: 'Accept', text: null, keepBoth: true }, 1, 0],
    ['.ratio-memory-reject', { decision: 'Reject', text: null }, 0, 1],
  ])('sends what %s says, locks the buttons meanwhile and hands on the outcome', (selector, body, keptCount, declinedCount) => {
    const { element, fixture, changed } = render(replacing(), false);
    let kept = 0;
    let declined = 0;
    fixture.componentInstance.kept.subscribe(() => kept++);
    fixture.componentInstance.declined.subscribe(() => declined++);

    tap(element, selector);
    fixture.detectChanges();
    expect(Array.from(element.querySelectorAll('button')).every((button) => button.disabled)).toBe(true);
    const request = TestBed.inject(HttpTestingController).expectOne(decisionUrl);
    expect(request.request.body).toEqual(body);
    request.flush(memoryOverview());

    expect([kept, declined, changed.length]).toEqual([keptCount, declinedCount, 1]);
  });

  it('shows the refusal of keeping both on the card and keeps the three buttons', () => {
    const { element, fixture, changed } = render(replacing(), false);

    tap(element, '.ratio-memory-keep-both');
    TestBed.inject(HttpTestingController).expectOne(decisionUrl).flush({ code: 'MemoryFull' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();

    expect(element.querySelector('.ratio-memory-error')?.textContent).toContain('ratio.memory.error.full');
    expect(element.querySelectorAll('button')).toHaveLength(3);
    expect(changed).toEqual([]);
  });

  it('does not press keep both with a held key', () => {
    const { element } = render(replacing(), false);
    const button = element.querySelector('.ratio-memory-keep-both') as HTMLButtonElement;
    const held = new KeyboardEvent('keydown', { key: 'Enter', repeat: true, bubbles: true, cancelable: true });

    button.dispatchEvent(held);

    expect(held.defaultPrevented).toBe(true);
  });

  it('shows under a run only the owner sentence with yes and no, without the model version', () => {
    const { element } = render(memoryCandidate({ keywords: ['Atlas'] }), false);

    expect(element.querySelector('.ratio-memory-original')?.textContent?.trim()).toBe('Antworte immer kurz.');
    expect(element.textContent).not.toContain('Keep answers short.');
    expect(element.querySelector('.ratio-memory-kind, .ratio-memory-version, .ratio-memory-hint:not(.ratio-memory-goes-along)')).toBeNull();
    expect(Array.from(element.querySelectorAll('button')).map((button) => button.textContent?.trim())).toEqual(['ratio.memory.yes', 'ratio.memory.no']);
  });

  it('shows under a run the pasted text a pasted command would store', () => {
    const { element } = render(memoryCandidate({ origin: 'PastedByCommand' }), false);

    expect(element.querySelector('.ratio-memory-text')?.textContent).toContain('Keep answers short.');
  });

  it('keeps the model version folded away on the memory page', () => {
    const { element } = render();

    expect(element.querySelector('details.ratio-memory-more .ratio-memory-version')).not.toBeNull();
    expect(element.querySelector('details.ratio-memory-more')?.hasAttribute('open')).toBe(false);
  });

  it('says it was declined only after the server took the no', () => {
    const { fixture, element } = render(memoryCandidate(), false);
    let declined = 0;
    fixture.componentInstance.declined.subscribe(() => declined++);
    (element.querySelector('.ratio-memory-reject') as HTMLButtonElement).click();
    expect(declined).toBe(0);
    TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush(memoryOverview());

    expect(declined).toBe(1);
  });

  it('does not say it was remembered when the server refused the yes', () => {
    const { fixture, element } = render(memoryCandidate(), false);
    let kept = 0;
    fixture.componentInstance.kept.subscribe(() => kept++);
    (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
    TestBed.inject(HttpTestingController)
      .expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`)
      .flush({ code: 'MemoryFull' }, { status: 409, statusText: 'Conflict' });

    expect(kept).toBe(0);
  });

  it('accepts the candidate text', () => {
    const { element, changed } = render();
    (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();

    const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ decision: 'Accept', text: null });
    request.flush(memoryOverview());
    expect(changed.length).toBe(1);
  });

  it('names the card by its text and every button by its action and the card text', async () => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', {
      'ratio.memory.action-for': '{{action}}: {{text}}',
      'ratio.memory.accept': 'Keep',
      'ratio.memory.change': 'Change',
      'ratio.memory.reject': 'Reject',
      'ratio.memory.delete': 'Delete',
      'ratio.memory.save': 'Save',
      'ratio.memory.version': 'Version for the model:',
      'ratio.memory.cancel-edit': 'Cancel',
    });
    await firstValueFrom(translate.use('en'));
    const { fixture, element } = render();
    const card = element.querySelector('.ratio-memory-card') as HTMLElement;

    expect(card.getAttribute('role')).toBe('group');
    expect(card.getAttribute('aria-label')).toBe('Version for the model: Keep answers short.');
    const labels = () => Array.from(element.querySelectorAll('button')).map((button) => button.getAttribute('aria-label'));
    expect(labels()).toEqual(['Keep', 'Change', 'Reject'].map((action) => `${action}: Version for the model: Keep answers short.`));

    (element.querySelector('.ratio-memory-change') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(labels()).toEqual(['Save: Version for the model: Keep answers short.', 'Cancel: Version for the model: Keep answers short.']);
  });

  it('names a rejected card and its delete button', async () => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', { 'ratio.memory.action-for': '{{action}}: {{text}}', 'ratio.memory.delete': 'Delete', 'ratio.memory.version': 'Version for the model:' });
    await firstValueFrom(translate.use('en'));
    const { element } = render(memoryCandidate({ status: 'Rejected' }));

    expect(element.querySelector('.ratio-memory-delete')?.getAttribute('aria-label')).toBe('Delete: Version for the model: Keep answers short.');
  });

  it('shows the full-memory text with the pointer under a run and the text without it on the memory page', () => {
    const shown = (onPage: boolean) => {
      const { fixture, element } = render();
      fixture.componentRef.setInput('onPage', onPage);
      fixture.detectChanges();
      (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
      TestBed.inject(HttpTestingController)
        .expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`)
        .flush({ code: 'MemoryFull' }, { status: 409, statusText: 'Conflict' });
      fixture.detectChanges();
      return element.querySelector('.ratio-memory-error')?.textContent?.trim();
    };

    expect(shown(false)).toBe('ratio.memory.error.full');
    expect(shown(true)).toBe('ratio.memory.error.full-on-page');
  });

  it('cancels the pending decision when the card is destroyed', () => {
    const { fixture, element, changed } = render();
    (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
    const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`);

    fixture.destroy();

    expect(request.cancelled).toBe(true);
    expect(changed.length).toBe(0);
  });

  it('changes the text and sends exactly what the owner wrote', () => {
    const { fixture, element } = render();
    (element.querySelector('.ratio-memory-change') as HTMLButtonElement).click();
    fixture.detectChanges();
    const edit = element.querySelector('.ratio-memory-edit') as HTMLTextAreaElement;
    expect(edit.value).toBe('Keep answers short.');
    typeInto(edit, 'Antworte höchstens in drei Sätzen.');
    fixture.detectChanges();
    (element.querySelector('.ratio-memory-save') as HTMLButtonElement).click();

    const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`);
    expect(request.request.body).toEqual({ decision: 'Change', text: 'Antworte höchstens in drei Sätzen.', kind: 'Preference', textKind: 'Speech' });
    request.flush(memoryOverview());
  });

  it('counts the characters of the edit field against the limit and ties the count to the field', () => {
    const { fixture, element } = render();
    (element.querySelector('.ratio-memory-change') as HTMLButtonElement).click();
    fixture.detectChanges();
    const edit = element.querySelector('.ratio-memory-edit') as HTMLTextAreaElement;
    const counter = element.querySelector('.ratio-memory-counter') as HTMLElement;

    expect(counter.textContent?.trim()).toBe('19 / 300');
    expect(edit.getAttribute('maxlength')).toBe('300');
    expect(edit.getAttribute('aria-describedby')).toContain(counter.id);
    const hint = element.querySelector(`#${edit.getAttribute('aria-describedby')!.split(' ')[1]}`);
    expect(hint?.textContent).toBe('ratio.memory.text-hint');
    typeInto(edit, 'Short.');
    fixture.detectChanges();
    expect(counter.textContent?.trim()).toBe('6 / 300');
    expect(counter.hasAttribute('aria-live')).toBe(false);
  });

  it('rejects the candidate and shows the refusal text of the server', () => {
    const { fixture, element, changed } = render();
    (element.querySelector('.ratio-memory-reject') as HTMLButtonElement).click();

    TestBed.inject(HttpTestingController)
      .expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`)
      .flush({ code: 'NotAllowed' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();

    expect(changed.length).toBe(0);
    expect(element.querySelector('.ratio-memory-error')?.textContent).toContain('ratio.memory.error.not-allowed');
  });

  it('reloads the overview after the replaced item changed meanwhile and shows that the proposal lapses', () => {
    const { fixture, element, changed, reloaded } = render(memoryCandidate({ replacesItemId: ITEM_ID, replacesText: 'Old text.' }));
    const fresh = memoryOverview([memoryItem({ text: 'Edited text.' })], [memoryCandidate({ replacesItemId: ITEM_ID, replacesText: 'Edited text.' })]);
    (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();

    const controller = TestBed.inject(HttpTestingController);
    controller
      .expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`)
      .flush({ code: 'ReplacedItemChanged' }, { status: 409, statusText: 'Conflict' });
    controller.expectOne('/api/memory').flush(fresh);
    fixture.detectChanges();

    expect(changed.length).toBe(0);
    expect(reloaded).toEqual([fresh]);
    expect(element.querySelector('.ratio-memory-error')?.textContent).toContain('ratio.memory.error.replaced-changed');
  });

  it.each([
    [{ code: 'ReplacedItemChanged' }, 409, 1],
    [{ code: 'MemoryFull' }, 409, 0],
    [{ code: 'NotAllowed' }, 409, 0],
    [{ code: 'Duplicate' }, 409, 0],
    [null, 500, 0],
  ])('emits lapsed only when the replaced item changed: %j with status %i emits %i', (body, status, expected) => {
    const { element, fixture } = render();
    let lapsed = 0;
    fixture.componentInstance.lapsed.subscribe(() => lapsed++);
    (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();

    const controller = TestBed.inject(HttpTestingController);
    controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush(body, { status, statusText: 'Error' });
    controller.match('/api/memory');
    expect(lapsed).toBe(expected);
  });

  it('emits started when a decision is sent', () => {
    const { element, fixture } = render();
    let started = 0;
    fixture.componentInstance.started.subscribe(() => started++);

    (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();

    expect(started).toBe(1);
    TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`);
  });

  it('does not reload the overview after other refusals, but reports every other 409 as refused', () => {
    const { element, fixture } = render();
    let refused = 0;
    fixture.componentInstance.refused.subscribe(() => refused++);
    (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();

    TestBed.inject(HttpTestingController)
      .expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`)
      .flush({ code: 'MemoryFull' }, { status: 409, statusText: 'Conflict' });
    expect(refused).toBe(1);
  });

  it.each([
    [{ code: 'ReplacedItemChanged' }, 409],
    [null, 404],
    [null, 500],
  ])('does not report a refusal for %j with status %i', (body, status) => {
    const { element, fixture } = render();
    let refused = 0;
    fixture.componentInstance.refused.subscribe(() => refused++);
    (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();

    const controller = TestBed.inject(HttpTestingController);
    controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush(body, { status, statusText: 'Error' });
    controller.match('/api/memory');
    expect(refused).toBe(0);
  });

  it('asks the owner to write the text of an empty pasted-command card and hides Keep', () => {
    const { element } = render(memoryCandidate({ proposedText: '', origin: 'PastedByCommand' }));

    expect(element.querySelector('.ratio-memory-write-yourself')?.textContent).toContain('ratio.memory.write-yourself');
    expect(element.querySelector('.ratio-memory-accept')).toBeNull();
    expect(element.querySelector('.ratio-memory-change')).not.toBeNull();
  });

  it('offers only Delete for an expired candidate', () => {
    const { element } = render(memoryCandidate({ status: 'Expired' }));

    expect(element.querySelector('.ratio-memory-delete')).not.toBeNull();
    expect(element.querySelector('.ratio-memory-accept')).toBeNull();
    expect(element.querySelector('.ratio-memory-change')).toBeNull();
    expect(element.querySelector('.ratio-memory-reject')).toBeNull();
  });

  it('offers only Delete for a rejected candidate', () => {
    const { element } = render(memoryCandidate({ status: 'Rejected' }));
    (element.querySelector('.ratio-memory-delete') as HTMLButtonElement).click();

    const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}`);
    expect(request.request.method).toBe('DELETE');
    request.flush(memoryOverview());
    expect(element.querySelector('.ratio-memory-accept')).toBeNull();
  });

  describe('kinds and keywords', () => {
    const field = (element: HTMLElement, selector: string) => element.querySelector(selector) as HTMLTextAreaElement & HTMLSelectElement;

    function openChange(candidate = anchoredCandidate()) {
      const rendered = render(candidate);
      (rendered.element.querySelector('.ratio-memory-change') as HTMLButtonElement).click();
      rendered.fixture.detectChanges();
      return rendered;
    }

    function type(element: HTMLElement, selector: string, value: string, fixture: { detectChanges: () => void }) {
      const target = field(element, selector);
      typeInto(target, value);
      fixture.detectChanges();
    }

    it('shows the kind label and the keywords of an anchored candidate as one line', () => {
      const { element } = render(anchoredCandidate());

      expect(element.textContent).toContain('ratio.memory.kind.project');
      const line = element.querySelector('.ratio-memory-hint');
      expect(line?.textContent).toContain('ratio.memory.keywords.label');
      expect(line?.textContent).toContain('Atlas, Ende März, end of March');
    });

    it('shows no keyword line for a preference card', () => {
      const { element } = render();

      expect(element.querySelector('.ratio-memory-hint')).toBeNull();
    });

    it('offers the four kinds and a keyword field prefilled with the keywords joined by a comma', () => {
      const { element } = openChange();

      const kind = field(element, '.ratio-memory-kind-choice');
      expect(kind.classList.contains('form-control')).toBe(true);
      expect(Array.from(kind.options).map((option) => option.value)).toEqual(['Preference', 'Rule', 'Project', 'Decision']);
      expect(kind.value).toBe('Project');
      expect(element.querySelector('.ratio-memory-edit-label[for="' + kind.id + '"]')?.textContent).toContain('ratio.memory.kind.label');
      const keywords = field(element, '.ratio-memory-keywords');
      expect(keywords.classList.contains('form-control')).toBe(true);
      expect(keywords.value).toBe('Atlas, Ende März, end of March');
      expect(element.querySelector('.ratio-memory-edit-label[for="' + keywords.id + '"]')?.textContent).toContain('ratio.memory.keywords.label');
    });

    it('requires a keyword for an anchored kind and hides the field for an always-on kind', () => {
      const { fixture, element } = openChange();
      const save = element.querySelector('.ratio-memory-save') as HTMLButtonElement;

      expect(save.disabled).toBe(false);
      type(element, '.ratio-memory-keywords', ' , \n , ', fixture);
      expect(save.disabled).toBe(true);
      type(element, '.ratio-memory-keywords', 'Atlas', fixture);
      expect(save.disabled).toBe(false);

      const kind = field(element, '.ratio-memory-kind-choice');
      kind.value = 'Rule';
      kind.dispatchEvent(new Event('change'));
      fixture.detectChanges();
      expect(element.querySelector('.ratio-memory-keywords')).toBeNull();
      expect(save.disabled).toBe(false);
    });

    it('sends the kind and the keywords split on commas and line breaks, trimmed, empty parts dropped', () => {
      const { fixture, element } = openChange();
      type(element, '.ratio-memory-keywords', ' Atlas ,, Spitex Zürich\n\n end of March ,', fixture);
      (element.querySelector('.ratio-memory-save') as HTMLButtonElement).click();

      const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`);
      expect(request.request.body).toEqual({
        decision: 'Change',
        text: 'Project Atlas is due at the end of March.',
        kind: 'Project',
        textKind: 'Speech',
        keywords: ['Atlas', 'Spitex Zürich', 'end of March'],
      });
      request.flush(memoryOverview());
    });

    it('sends no keywords when the owner changes an anchored candidate to an always-on kind', () => {
      const { fixture, element } = openChange();
      const kind = field(element, '.ratio-memory-kind-choice');
      kind.value = 'Decision';
      kind.dispatchEvent(new Event('change'));
      kind.value = 'Rule';
      kind.dispatchEvent(new Event('change'));
      fixture.detectChanges();
      (element.querySelector('.ratio-memory-save') as HTMLButtonElement).click();

      const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`);
      expect(request.request.body).toEqual({ decision: 'Change', text: 'Project Atlas is due at the end of March.', kind: 'Rule', textKind: 'Speech' });
      expect('keywords' in request.request.body).toBe(false);
      request.flush(memoryOverview());
    });

    it('lets the owner turn a preference into a project with keywords', () => {
      const { fixture, element } = openChange(memoryCandidate());
      expect(element.querySelector('.ratio-memory-keywords')).toBeNull();
      const kind = field(element, '.ratio-memory-kind-choice');
      kind.value = 'Project';
      kind.dispatchEvent(new Event('change'));
      fixture.detectChanges();
      const save = element.querySelector('.ratio-memory-save') as HTMLButtonElement;
      expect(save.disabled).toBe(true);
      type(element, '.ratio-memory-keywords', 'Atlas', fixture);
      save.click();

      const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`);
      expect(request.request.body).toEqual({ decision: 'Change', text: 'Keep answers short.', kind: 'Project', textKind: 'Speech', keywords: ['Atlas'] });
      request.flush(memoryOverview());
    });

    it('sends nothing but the decision when an anchored candidate is kept as shown', () => {
      const { element } = render(anchoredCandidate());
      (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();

      const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`);
      expect(request.request.body).toEqual({ decision: 'Accept', text: null });
      request.flush(memoryOverview());
    });

    it('shows the keyword field of a pasted anchored card at once, without Keep', () => {
      const { element } = render(anchoredCandidate({ origin: 'PastedByCommand', keywords: [] }));

      expect(element.querySelector('.ratio-memory-keywords')).not.toBeNull();
      expect((element.querySelector('.ratio-memory-keywords') as HTMLTextAreaElement).value).toBe('');
      expect((element.querySelector('.ratio-memory-save') as HTMLButtonElement).disabled).toBe(true);
      expect(element.querySelector('.ratio-memory-accept')).toBeNull();
    });

    it('keeps a pasted anchored card with the keywords the owner wrote', () => {
      const { fixture, element } = render(anchoredCandidate({ origin: 'PastedByCommand', keywords: [] }));
      type(element, '.ratio-memory-keywords', 'Atlas', fixture);
      (element.querySelector('.ratio-memory-save') as HTMLButtonElement).click();

      const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`);
      expect(request.request.body).toEqual({ decision: 'Change', text: 'Project Atlas is due at the end of March.', kind: 'Project', textKind: 'Speech', keywords: ['Atlas'] });
      request.flush(memoryOverview());
    });

    it('does not open the editor for a pasted card of an always-on kind', () => {
      const { element } = render(memoryCandidate({ origin: 'PastedByCommand' }));

      expect(element.querySelector('.ratio-memory-keywords')).toBeNull();
      expect(element.querySelector('.ratio-memory-accept')).not.toBeNull();
    });

    it('shows the refusal KeywordsInvalid with its text', () => {
      const { fixture, element } = openChange();
      (element.querySelector('.ratio-memory-save') as HTMLButtonElement).click();
      TestBed.inject(HttpTestingController)
        .expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`)
        .flush({ code: 'KeywordsInvalid' }, { status: 400, statusText: 'Bad Request' });
      fixture.detectChanges();

      expect(element.querySelector('.ratio-memory-error')?.textContent).toContain('ratio.memory.error.keywords-invalid');
    });

    describe('accessibility of the keyword field', () => {
      const keywords = (element: HTMLElement) => element.querySelector('.ratio-memory-keywords') as HTMLTextAreaElement;
      const describedBy = (element: HTMLElement) => (keywords(element).getAttribute('aria-describedby') ?? '').split(' ');

      it('is not invalid before anything went wrong and points to the hint', () => {
        const { element } = openChange();

        expect(keywords(element).hasAttribute('aria-invalid')).toBe(false);
        expect(describedBy(element)).toEqual([element.querySelector('.ratio-memory-hint')?.id]);
      });

      it('is invalid and points to the limit message while a limit is broken', () => {
        const { fixture, element } = openChange();
        type(element, '.ratio-memory-keywords', 'a, b, c, d, e, f, g, h, i', fixture);

        expect(keywords(element).getAttribute('aria-invalid')).toBe('true');
        const message = element.querySelector('#ratio-memory-candidate-keywords-problem-' + CANDIDATE_ID) as HTMLElement;
        expect(describedBy(element)).toContain(message.id);
        expect(describedBy(element)).toContain(element.querySelector('.ratio-memory-hint')?.id);
      });

      it('is invalid and points to the error message after the refusal KeywordsInvalid, and not after another refusal', () => {
        const { fixture, element } = openChange();
        (element.querySelector('.ratio-memory-save') as HTMLButtonElement).click();
        TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush({ code: 'KeywordsInvalid' }, { status: 400, statusText: 'Bad Request' });
        fixture.detectChanges();

        const error = element.querySelector('.ratio-memory-error') as HTMLElement;
        expect(error.id).not.toBe('');
        expect(keywords(element).getAttribute('aria-invalid')).toBe('true');
        expect(describedBy(element)).toContain(error.id);

        (element.querySelector('.ratio-memory-save') as HTMLButtonElement).click();
        TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush({ code: 'Duplicate' }, { status: 409, statusText: 'Conflict' });
        fixture.detectChanges();
        expect(keywords(element).hasAttribute('aria-invalid')).toBe(false);
        expect(describedBy(element)).toEqual([element.querySelector('.ratio-memory-hint')?.id]);
      });
    });

    describe('keyword limits', () => {
      const problem = (element: HTMLElement) => element.querySelector('#ratio-memory-candidate-keywords-problem-' + CANDIDATE_ID);
      const eight = 'one, two, three, four, five, six, seven, eight';

      it('refuses a ninth keyword: Save stays disabled and the message stands at the field', () => {
        const { fixture, element } = openChange();
        const save = element.querySelector('.ratio-memory-save') as HTMLButtonElement;

        expect(problem(element)).toBeNull();
        type(element, '.ratio-memory-keywords', eight + ', nine', fixture);
        expect(save.disabled).toBe(true);
        expect(problem(element)?.textContent).toContain('ratio.memory.keywords.too-many');
        type(element, '.ratio-memory-keywords', eight, fixture);
        expect(save.disabled).toBe(false);
        expect(problem(element)).toBeNull();
      });

      it.each([['x'.repeat(41)], ['a'], ['Atlas, --']])('refuses the keyword field "%s" with the message for a bad keyword', (value) => {
        const { fixture, element } = openChange();
        type(element, '.ratio-memory-keywords', value, fixture);

        expect((element.querySelector('.ratio-memory-save') as HTMLButtonElement).disabled).toBe(true);
        expect(problem(element)?.textContent).toContain('ratio.memory.keywords.bad-keyword');
      });

      it('shows no message while the field is empty, only a disabled Save', () => {
        const { fixture, element } = openChange();
        type(element, '.ratio-memory-keywords', ' , ', fixture);

        expect((element.querySelector('.ratio-memory-save') as HTMLButtonElement).disabled).toBe(true);
        expect(problem(element)).toBeNull();
      });

      it('sends eight keywords of 40 characters at most', () => {
        const longest = 'y'.repeat(40);
        const { fixture, element } = openChange();
        type(element, '.ratio-memory-keywords', eight.replace('eight', longest), fixture);
        (element.querySelector('.ratio-memory-save') as HTMLButtonElement).click();

        const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`);
        expect(request.request.body.keywords).toHaveLength(8);
        expect(request.request.body.keywords[7]).toBe(longest);
        request.flush(memoryOverview());
      });

      it('does not check keywords for an always-on kind', () => {
        const { fixture, element } = openChange();
        type(element, '.ratio-memory-keywords', eight + ', nine', fixture);
        const kind = field(element, '.ratio-memory-kind-choice');
        kind.value = 'Rule';
        kind.dispatchEvent(new Event('change'));
        fixture.detectChanges();

        expect((element.querySelector('.ratio-memory-save') as HTMLButtonElement).disabled).toBe(false);
        expect(problem(element)).toBeNull();
      });
    });
  });

  it('moves the focus into the editor on Change, and Escape cancels it and gives the focus back', async () => {
    const { fixture, element } = render();
    document.body.appendChild(element);
    (element.querySelector('.ratio-memory-change') as HTMLButtonElement).click();
    fixture.detectChanges();
    await fixture.whenStable();
    const editor = element.querySelector('.ratio-memory-edit') as HTMLTextAreaElement;
    expect(document.activeElement).toBe(editor);

    const escape = new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true });
    editor.dispatchEvent(escape);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(escape.defaultPrevented).toBe(true);
    expect(element.querySelector('.ratio-memory-edit')).toBeNull();
    expect(document.activeElement).toBe(element.querySelector('.ratio-memory-change'));
    element.remove();
  });
  function press(element: HTMLElement, selector: string, key: string, repeat: boolean): boolean {
    const event = new KeyboardEvent('keydown', { key, repeat, bubbles: true, cancelable: true });
    element.querySelector(selector)!.dispatchEvent(event);
    return event.defaultPrevented;
  }

  function edit(fixture: { detectChanges(): void }, element: HTMLElement): void {
    (element.querySelector('.ratio-memory-change') as HTMLButtonElement).click();
    fixture.detectChanges();
  }

  it.each(['Enter', ' '])('takes a repeating %j keydown away from the buttons that write, a first press stays', (key) => {
    const { fixture, element } = render();
    const refused = (selector: string) => {
      expect(press(element, selector, key, true)).toBe(true);
      expect(press(element, selector, key, false)).toBe(false);
    };

    refused('.ratio-memory-accept');
    refused('.ratio-memory-reject');
    edit(fixture, element);
    refused('.ratio-memory-save');
  });

  it('lets a repeating Enter type no line into the editor, a first press stays', () => {
    const { fixture, element } = render();
    edit(fixture, element);

    expect(press(element, '.ratio-memory-edit', 'Enter', true)).toBe(true);
    expect(press(element, '.ratio-memory-edit', 'Enter', false)).toBe(false);
    expect(press(element, '.ratio-memory-edit', ' ', true)).toBe(false);
  });

  it.each(['Enter', ' '])('takes a repeating %j keydown away from the Delete button of a rejected candidate, a first press stays', (key) => {
    const { element } = render(memoryCandidate({ status: 'Rejected' }));

    expect(press(element, '.ratio-memory-delete', key, true)).toBe(true);
    expect(press(element, '.ratio-memory-delete', key, false)).toBe(false);
  });

  it.each(['Enter', ' '])('takes a repeating %j keydown away from the Delete button of an expired candidate, a first press stays', (key) => {
    const { element } = render(memoryCandidate({ status: 'Expired' }));

    expect(press(element, '.ratio-memory-delete', key, true)).toBe(true);
    expect(press(element, '.ratio-memory-delete', key, false)).toBe(false);
  });

  it('cancels a Space release on a button that writes whose Space went down elsewhere', () => {
    const { element } = render();
    const release = new KeyboardEvent('keyup', { key: ' ', bubbles: true, cancelable: true });

    element.querySelector('.ratio-memory-accept')!.dispatchEvent(release);

    expect(release.defaultPrevented).toBe(true);
  });

  it('shows the own sentence first and the version for the model below it, each labelled', () => {
    const { element } = render();

    const own = element.querySelector('.ratio-memory-original') as HTMLElement;
    const version = element.querySelector('.ratio-memory-version') as HTMLElement;
    expect(own.textContent).toContain('ratio.memory.original');
    expect(own.textContent).toContain('Antworte immer kurz.');
    expect(version.textContent).toContain('ratio.memory.version');
    expect(version.querySelector('.ratio-memory-text')?.textContent?.trim()).toBe('Keep answers short.');
    expect(own.compareDocumentPosition(version) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it('keeps a space between each label and its sentence', () => {
    const { element } = render();
    const read = (selector: string) => element.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim();

    expect(read('.ratio-memory-version')).toBe('ratio.memory.version Keep answers short.');
    expect(read('.ratio-memory-original')).toMatch(/^ratio\.memory\.original \S/);
  });

  it('shares no id with the same card on the memory page, which can stand in the document at the same time', () => {
    const ids = (onPage: boolean): string[] => {
      const fixture = TestBed.createComponent(MemoryCandidateCardComponent);
      fixture.componentRef.setInput('candidate', memoryCandidate());
      fixture.componentRef.setInput('onPage', onPage);
      fixture.componentInstance.startEdit();
      fixture.detectChanges();
      return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('[id]')).map((node) => node.id);
    };

    const onPage = ids(true);
    expect(onPage.length).toBeGreaterThan(0);
    expect(ids(false).filter((id) => onPage.includes(id))).toEqual([]);
  });
});
