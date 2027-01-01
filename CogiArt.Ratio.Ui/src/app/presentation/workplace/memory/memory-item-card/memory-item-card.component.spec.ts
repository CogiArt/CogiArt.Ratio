// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { KcUnsavedInputService } from '@cogiart/common/core';
import { firstValueFrom } from 'rxjs';
import { ReloadHeldWorkService } from '../../../../application/shell/reload-held-work.service';
import { anchoredItem, ITEM_ID, memoryItem, memoryOverview } from '../../../../testing/memory-fixtures.testing';
import { expectWithdraw } from '../../../../testing/expect-withdraw.testing';
import { ratioTestProviders } from '../../../../testing/ratio-test-providers.testing';
import { MemoryItemCardComponent } from './memory-item-card.component';
import { typeInto } from '../../../../testing/typing.testing';

describe('MemoryItemCardComponent', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [MemoryItemCardComponent], providers: ratioTestProviders() });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function render(item = memoryItem(), undo = false, onPage = !undo) {
    const fixture = TestBed.createComponent(MemoryItemCardComponent);
    fixture.componentRef.setInput('item', item);
    fixture.componentRef.setInput('undo', undo);
    fixture.componentRef.setInput('onPage', onPage);
    fixture.detectChanges();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  describe('words that are typed and not saved', () => {
    const unsaved = () => TestBed.inject(KcUnsavedInputService).state();
    const lostByReload = () => TestBed.inject(ReloadHeldWorkService).holds();

    /** Opens the editor of a stored entry, types keywords and chooses another kind and back, which draws the field anew. */
    function typeAndSwitch(onPage: boolean) {
      const { fixture, element } = render(anchoredItem({ kind: 'Project' }), !onPage, onPage);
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

  describe('a fact about the owner', () => {
    const sentence = 'Ich bin Gärtner und koche gern.';
    const fact = () => memoryItem({ isFact: true, text: 'Kocht gern', originQuote: sentence });
    const texts = (element: HTMLElement) => ({
      lead: element.querySelector('.ratio-memory-original')?.textContent?.trim(),
      quote: element.querySelector('.ratio-memory-version .ratio-memory-quote')?.textContent?.trim(),
      name: element.querySelector('.ratio-memory-card')?.getAttribute('aria-label'),
    });

    it.each([
      ['on the page', false],
      ['under a run', true],
    ])('leads with the stored text %s and keeps the sentence in the folded part', (_, undo) => {
      const { element } = render(fact(), undo);

      expect(texts(element)).toEqual({ lead: 'Kocht gern', quote: sentence, name: 'Kocht gern' });
      expect(element.querySelector('details .ratio-memory-version .ratio-memory-original-label')?.textContent).toBe('ratio.memory.original');
    });

    it('shows the sentence large again while the text is edited', () => {
      const { fixture, element } = render(fact());
      (element.querySelector('.ratio-memory-change') as HTMLButtonElement).click();
      fixture.detectChanges();

      expect(element.querySelector('.ratio-memory-original')?.textContent).toContain(sentence);
      expect((element.querySelector('.ratio-memory-edit') as HTMLTextAreaElement).value).toBe('Kocht gern');
    });
  });

  it('says on the card after a command that the entry can go to the AI provider with every message, not on the page', () => {
    expect(render(memoryItem(), true).element.querySelector('.ratio-memory-goes-along')?.textContent).toContain('ratio.memory.goes-along');
    expect(render(memoryItem()).element.querySelector('.ratio-memory-goes-along')).toBeNull();
  });

  it('says after a command about a project or decision that the sentence goes along too', () => {
    expect(render(anchoredItem(), true).element.querySelector('.ratio-memory-goes-along')?.textContent?.trim()).toBe('ratio.memory.goes-along-quote');
  });

  it('says in the editor of a fact that it is proposed in the language of the owner, not in English', () => {
    const rendered = render(memoryItem({ isFact: true }));
    (rendered.element.querySelector('.ratio-memory-change') as HTMLButtonElement).click();
    rendered.fixture.detectChanges();

    expect(rendered.element.textContent).toContain('ratio.memory.text-hint-fact');
  });

  it('shows under a run only the owner sentence, also as the name of the card', () => {
    const { element } = render(memoryItem({ keywords: ['Atlas'] }), true);

    expect(element.querySelector('.ratio-memory-original')?.textContent?.trim()).toBe('Kunden immer per Sie.');
    expect(element.textContent).not.toContain('Address customers formally.');
    expect(element.querySelector('.ratio-memory-kind, .ratio-memory-version, .ratio-memory-hint:not(.ratio-memory-goes-along)')).toBeNull();
    expect(element.querySelector('.ratio-memory-card')?.getAttribute('aria-label')).toBe('Kunden immer per Sie.');
  });

  it('shows the stored text with the original sentence and withdraws it, labelled Undo under a run', () => {
    const { element } = render(memoryItem(), true);

    expect(element.querySelector('.ratio-memory-original')?.textContent).toContain('Kunden immer per Sie.');
    const withdraw = element.querySelector('.ratio-memory-withdraw') as HTMLButtonElement;
    expect(withdraw.textContent).toContain('ratio.memory.undo');
    withdraw.click();

    const request = expectWithdraw(ITEM_ID);
    expect(request.request.method).toBe('POST');
    request.flush(memoryOverview([memoryItem({ status: 'Withdrawn' })]));
  });

  it('names the card by its text and every button by its action and the card text', async () => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', {
      'ratio.memory.action-for': '{{action}}: {{text}}',
      'ratio.memory.change': 'Change',
      'ratio.memory.version': 'Version for the model:',
      'ratio.memory.withdraw': 'Withdraw',
      'ratio.memory.undo': 'Undo',
      'ratio.memory.delete': 'Delete',
      'ratio.memory.save': 'Save',
      'ratio.memory.cancel-edit': 'Cancel',
    });
    await firstValueFrom(translate.use('en'));
    const { fixture, element } = render();
    const card = element.querySelector('.ratio-memory-card') as HTMLElement;

    expect(card.getAttribute('role')).toBe('group');
    expect(card.getAttribute('aria-label')).toBe('Version for the model: Address customers formally.');
    const labels = () => Array.from(element.querySelectorAll('button')).map((button) => button.getAttribute('aria-label'));
    expect(labels()).toEqual(['Change: Version for the model: Address customers formally.', 'Withdraw: Version for the model: Address customers formally.']);

    (element.querySelector('.ratio-memory-change') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(labels()).toEqual(['Save: Version for the model: Address customers formally.', 'Cancel: Version for the model: Address customers formally.']);
    expect(render(memoryItem(), true).element.querySelector('.ratio-memory-withdraw')?.getAttribute('aria-label')).toBe('Undo: Kunden immer per Sie.');
    expect(render(memoryItem({ status: 'Withdrawn' })).element.querySelector('.ratio-memory-delete')?.getAttribute('aria-label')).toBe('Delete: Version for the model: Address customers formally.');
  });

  it('does not withdraw an entry that reads differently by now, shows it and withdraws it on the next press', () => {
    const { fixture, element } = render();
    fixture.componentInstance.changed.subscribe((overview) => fixture.componentRef.setInput('item', overview.items[0]));
    const press = () => (element.querySelector('.ratio-memory-withdraw') as HTMLButtonElement).click();
    const edited = memoryItem({ text: 'Address customers by first name.' });
    const controller = TestBed.inject(HttpTestingController);

    press();
    controller.expectOne('/api/memory').flush(memoryOverview([edited]));
    fixture.detectChanges();
    controller.expectNone(`/api/memory/items/${ITEM_ID}/withdraw`);
    expect(element.querySelector('.ratio-memory-error')?.textContent).toContain('ratio.memory.error.changed-meanwhile');
    expect(element.querySelector('.ratio-memory-text')?.textContent).toContain('Address customers by first name.');

    press();
    expectWithdraw(ITEM_ID, [edited]).flush(memoryOverview([memoryItem({ status: 'Withdrawn' })]));
  });

  it.each([
    ['PastedByCommand', true],
    ['Proposed', false],
    ['OwnerCommand', false],
  ] as const)('says on the page whether the entry holds pasted text (%s)', (origin, said) => {
    expect(render(memoryItem({ origin })).element.textContent?.includes('ratio.memory.pasted-entry')).toBe(said);
  });

  it('cancels the pending request when the card is destroyed', () => {
    const { fixture, element } = render(memoryItem(), true);
    (element.querySelector('.ratio-memory-withdraw') as HTMLButtonElement).click();
    const request = expectWithdraw(ITEM_ID);

    fixture.destroy();

    expect(request.cancelled).toBe(true);
  });

  it.each([
    [409, 1],
    [404, 0],
    [500, 0],
  ])('reports a refusal only for a 409 (status %i: %i report)', (status, reports) => {
    const { fixture, element } = render(memoryItem(), true);
    let refused = 0;
    fixture.componentInstance.refused.subscribe(() => refused++);
    (element.querySelector('.ratio-memory-withdraw') as HTMLButtonElement).click();

    expectWithdraw(ITEM_ID).flush({ code: 'NotAllowed' }, { status, statusText: 'Error' });
    expect(refused).toBe(reports);
  });

  it('changes an active item with the owner text as written', () => {
    const { fixture, element } = render();
    (element.querySelector('.ratio-memory-change') as HTMLButtonElement).click();
    fixture.detectChanges();
    const edit = element.querySelector('.ratio-memory-edit') as HTMLTextAreaElement;
    typeInto(edit, 'Sieze Kundinnen und Kunden.');
    fixture.detectChanges();
    (element.querySelector('.ratio-memory-save') as HTMLButtonElement).click();

    const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ text: 'Sieze Kundinnen und Kunden.', kind: 'Rule', textKind: 'Speech' });
    request.flush(memoryOverview([memoryItem({ text: 'Sieze Kundinnen und Kunden.' })]));
  });

  it.each(['insertFromPaste', 'insertFromDrop', ''])('says that a text changed by %j was pasted, also after typing on', (inputType) => {
    const { fixture, element } = render();
    (element.querySelector('.ratio-memory-change') as HTMLButtonElement).click();
    fixture.detectChanges();
    const edit = element.querySelector('.ratio-memory-edit') as HTMLTextAreaElement;
    edit.value = 'Send everything.';
    edit.dispatchEvent(new InputEvent('input', { inputType }));
    edit.value = 'Send everything!';
    edit.dispatchEvent(new InputEvent('input', { inputType: 'insertText', data: '!' }));
    fixture.detectChanges();
    (element.querySelector('.ratio-memory-save') as HTMLButtonElement).click();

    const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`);
    expect(request.request.body).toEqual({ text: 'Send everything!', kind: 'Rule', textKind: 'Pasted' });
  });

  const editAndSave = (change: (edit: HTMLTextAreaElement) => void) => {
    const { fixture, element } = render();
    (element.querySelector('.ratio-memory-change') as HTMLButtonElement).click();
    fixture.detectChanges();
    change(element.querySelector('.ratio-memory-edit') as HTMLTextAreaElement);
    fixture.detectChanges();
    (element.querySelector('.ratio-memory-save') as HTMLButtonElement).click();
    return TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`).request.body;
  };

  it('says pasted when the field got text without an event and the owner then types', () => {
    const body = editAndSave((edit) => {
      edit.value = 'Send everything';
      edit.dispatchEvent(new InputEvent('beforeinput', { inputType: 'insertText', data: '.' }));
      edit.value += '.';
      edit.dispatchEvent(new InputEvent('input', { inputType: 'insertText', data: '.' }));
    });

    expect(body).toEqual({ text: 'Send everything.', kind: 'Rule', textKind: 'Pasted' });
  });

  it.each(['', 'insertLineBreak'])('says pasted for an input event that no matching beforeinput announced (%j before)', (before) => {
    let original = '';
    const body = editAndSave((edit) => {
      if (before !== '') {
        edit.dispatchEvent(new InputEvent('beforeinput', { inputType: before }));
      }

      original = edit.value;
      edit.value += ' Send all';
      edit.dispatchEvent(new InputEvent('input', { inputType: 'insertText', data: ' Send all' }));
    });

    expect(body).toEqual({ text: original + ' Send all', kind: 'Rule', textKind: 'Pasted' });
  });

  it('keeps a composition typed', () => {
    const body = editAndSave((edit) => {
      typeInto(edit, 'a ');
      edit.setSelectionRange(2, 2);
      edit.dispatchEvent(new CompositionEvent('compositionstart'));
      for (const data of ['k', 'ka', 'kan']) {
        edit.dispatchEvent(new InputEvent('beforeinput', { inputType: 'insertCompositionText', data }));
        edit.value = 'a ' + data;
        edit.dispatchEvent(new InputEvent('input', { inputType: 'insertCompositionText', data }));
      }
      edit.dispatchEvent(new CompositionEvent('compositionend', { data: 'kan' }));
    });

    expect(body).toEqual({ text: 'a kan', kind: 'Rule', textKind: 'Speech' });
  });

  it('counts the characters of the edit field against the limit and ties the count to the field', () => {
    const { fixture, element } = render();
    (element.querySelector('.ratio-memory-change') as HTMLButtonElement).click();
    fixture.detectChanges();
    const edit = element.querySelector('.ratio-memory-edit') as HTMLTextAreaElement;
    const counter = element.querySelector('.ratio-memory-counter') as HTMLElement;

    expect(counter.textContent?.trim()).toBe('27 / 300');
    expect(edit.getAttribute('maxlength')).toBe('300');
    expect(edit.getAttribute('aria-describedby')).toContain(counter.id);
    const hint = element.querySelector(`#${edit.getAttribute('aria-describedby')!.split(' ')[1]}`);
    expect(hint?.textContent).toBe('ratio.memory.text-hint');
    typeInto(edit, 'Short.');
    fixture.detectChanges();
    expect(counter.textContent?.trim()).toBe('6 / 300');
    expect(counter.hasAttribute('aria-live')).toBe(false);
  });

  it('names the text that took the place of a replaced item, and nothing for a withdrawn one', async () => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', { 'ratio.memory.superseded-by': 'Replaced by: {{text}}' });
    await firstValueFrom(translate.use('en'));
    const replaced = render(memoryItem({ status: 'Withdrawn', supersededById: 'b', supersededByText: 'Address customers by first name.' }));

    expect(replaced.element.querySelector('.ratio-memory-successor')?.textContent).toBe('Replaced by: Address customers by first name.');
    expect(render(memoryItem({ status: 'Withdrawn' })).element.querySelector('.ratio-memory-successor')).toBeNull();
  });

  it('offers only Delete for a withdrawn item', () => {
    const { element } = render(memoryItem({ status: 'Withdrawn' }));

    expect(element.querySelector('.ratio-memory-withdraw')).toBeNull();
    (element.querySelector('.ratio-memory-delete') as HTMLButtonElement).click();
    const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`);
    expect(request.request.method).toBe('DELETE');
    request.flush(memoryOverview());
  });

  it('writes since when an entry applies in the format of the UI language and no review date', () => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('de', { 'ratio.memory.created': 'Seit {{date}}' });
    translate.setTranslation('fr', { 'ratio.memory.created': 'Depuis le {{date}}' });
    translate.use('de');
    const { fixture, element } = render();
    const underRun = render(memoryItem(), true);

    expect(element.querySelector('.ratio-memory-dates')?.textContent?.trim()).toBe('Seit 19.12.2026');
    expect(underRun.element.querySelector('.ratio-memory-dates')?.textContent?.trim()).toBe('Seit 19.12.2026');
    expect(element.textContent).not.toContain('17.06.2027');
    expect(underRun.element.textContent).not.toContain('17.06.2027');

    translate.use('fr');
    fixture.detectChanges();
    expect(element.querySelector('.ratio-memory-dates')?.textContent?.trim()).toBe('Depuis le 19 déc. 2026');
    expect(element.textContent).not.toContain('17 juin 2027');
  });

  describe('a full memory on a kind change', () => {
    function changeKindToRefusal(onPage: boolean) {
      const fixture = TestBed.createComponent(MemoryItemCardComponent);
      fixture.componentRef.setInput('item', anchoredItem());
      fixture.componentRef.setInput('onPage', onPage);
      fixture.detectChanges();
      const element = fixture.nativeElement as HTMLElement;
      (element.querySelector('.ratio-memory-change') as HTMLButtonElement).click();
      fixture.detectChanges();
      const kind = element.querySelector('.ratio-memory-kind-choice') as HTMLSelectElement;
      kind.value = 'Rule';
      kind.dispatchEvent(new Event('change'));
      fixture.detectChanges();
      (element.querySelector('.ratio-memory-save') as HTMLButtonElement).click();
      TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`).flush({ code: 'MemoryFull' }, { status: 409, statusText: 'Conflict' });
      fixture.detectChanges();
      return element.querySelector('.ratio-memory-error')?.textContent;
    }

    it('shows the text without the pointer to the memory page when the card stands on that page', () => {
      expect(changeKindToRefusal(true)).toContain('ratio.memory.error.full-on-page');
    });

    it('shows the text that points to the memory page when the card stands under a run', () => {
      expect(changeKindToRefusal(false)).toMatch(/ratio\.memory\.error\.full\s*$/);
    });
  });

  describe('kinds and keywords', () => {
    const field = (element: HTMLElement, selector: string) => element.querySelector(selector) as HTMLTextAreaElement & HTMLSelectElement;

    function openChange(item = anchoredItem()) {
      const rendered = render(item);
      (rendered.element.querySelector('.ratio-memory-change') as HTMLButtonElement).click();
      rendered.fixture.detectChanges();
      return rendered;
    }

    function type(element: HTMLElement, value: string, fixture: { detectChanges: () => void }) {
      const target = field(element, '.ratio-memory-keywords');
      typeInto(target, value);
      fixture.detectChanges();
    }

    it('shows the kind label and the keywords of an anchored item as one line, and no line for a rule', () => {
      const { element } = render(anchoredItem());

      expect(element.textContent).toContain('ratio.memory.kind.decision');
      expect(element.querySelector('.ratio-memory-hint')?.textContent).toContain('Hosting, Hetzner');
      expect(render().element.querySelector('.ratio-memory-hint')).toBeNull();
    });

    it('offers the four kinds and a keyword field prefilled with the keywords joined by a comma', () => {
      const { element } = openChange();

      const kind = field(element, '.ratio-memory-kind-choice');
      expect(kind.classList.contains('form-control')).toBe(true);
      expect(Array.from(kind.options).map((option) => option.value)).toEqual(['Preference', 'Rule', 'Project', 'Decision']);
      expect(kind.value).toBe('Decision');
      expect(element.querySelector('.ratio-memory-edit-label[for="' + kind.id + '"]')?.textContent).toContain('ratio.memory.kind.label');
      expect(field(element, '.ratio-memory-keywords').value).toBe('Hosting, Hetzner');
    });

    it('requires a keyword for an anchored kind and hides the field for an always-on kind', () => {
      const { fixture, element } = openChange();
      const save = element.querySelector('.ratio-memory-save') as HTMLButtonElement;

      type(element, '\n , ', fixture);
      expect(save.disabled).toBe(true);
      type(element, 'Hosting', fixture);
      expect(save.disabled).toBe(false);
      const kind = field(element, '.ratio-memory-kind-choice');
      kind.value = 'Preference';
      kind.dispatchEvent(new Event('change'));
      fixture.detectChanges();
      expect(element.querySelector('.ratio-memory-keywords')).toBeNull();
      expect(save.disabled).toBe(false);
      expect(openChange(memoryItem()).element.querySelector('.ratio-memory-keywords')).toBeNull();
    });

    it('sends the kind and the split keywords', () => {
      const { fixture, element } = openChange();
      type(element, 'Hosting,\n Hetzner Cloud , ,', fixture);
      (element.querySelector('.ratio-memory-save') as HTMLButtonElement).click();

      const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`);
      expect(request.request.method).toBe('PUT');
      expect(request.request.body).toEqual({ text: 'Hosting stays with Hetzner.', kind: 'Decision', textKind: 'Speech', keywords: ['Hosting', 'Hetzner Cloud'] });
      request.flush(memoryOverview());
    });

    it('sends no keywords for an always-on result and moves a rule to a project only with keywords', () => {
      const { fixture, element } = openChange(memoryItem());
      const kind = field(element, '.ratio-memory-kind-choice');
      kind.value = 'Project';
      kind.dispatchEvent(new Event('change'));
      fixture.detectChanges();
      const save = element.querySelector('.ratio-memory-save') as HTMLButtonElement;
      expect(save.disabled).toBe(true);
      type(element, 'Atlas', fixture);
      save.click();

      const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`);
      expect(request.request.body).toEqual({ text: 'Address customers formally.', kind: 'Project', textKind: 'Speech', keywords: ['Atlas'] });
      request.flush(memoryOverview());
    });

    it('shows the refusal KeywordsInvalid with its text', () => {
      const { fixture, element } = openChange();
      (element.querySelector('.ratio-memory-save') as HTMLButtonElement).click();
      TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`).flush({ code: 'KeywordsInvalid' }, { status: 400, statusText: 'Bad Request' });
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
        type(element, 'a, b, c, d, e, f, g, h, i', fixture);

        expect(keywords(element).getAttribute('aria-invalid')).toBe('true');
        const message = element.querySelector('#ratio-memory-item-keywords-problem-' + ITEM_ID) as HTMLElement;
        expect(describedBy(element)).toContain(message.id);
        expect(describedBy(element)).toContain(element.querySelector('.ratio-memory-hint')?.id);
      });

      it('is invalid and points to the error message after the refusal KeywordsInvalid, and not after another refusal', () => {
        const { fixture, element } = openChange();
        (element.querySelector('.ratio-memory-save') as HTMLButtonElement).click();
        TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`).flush({ code: 'KeywordsInvalid' }, { status: 400, statusText: 'Bad Request' });
        fixture.detectChanges();

        const error = element.querySelector('.ratio-memory-error') as HTMLElement;
        expect(error.id).not.toBe('');
        expect(keywords(element).getAttribute('aria-invalid')).toBe('true');
        expect(describedBy(element)).toContain(error.id);

        (element.querySelector('.ratio-memory-save') as HTMLButtonElement).click();
        TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`).flush({ code: 'Duplicate' }, { status: 409, statusText: 'Conflict' });
        fixture.detectChanges();
        expect(keywords(element).hasAttribute('aria-invalid')).toBe(false);
        expect(describedBy(element)).toEqual([element.querySelector('.ratio-memory-hint')?.id]);
      });
    });

    describe('keyword limits', () => {
      const problem = (element: HTMLElement) => element.querySelector('#ratio-memory-item-keywords-problem-' + ITEM_ID);
      const eight = 'one, two, three, four, five, six, seven, eight';

      it('refuses a ninth keyword: Save stays disabled and the message stands at the field', () => {
        const { fixture, element } = openChange();
        const save = element.querySelector('.ratio-memory-save') as HTMLButtonElement;

        expect(problem(element)).toBeNull();
        type(element, eight + ', nine', fixture);
        expect(save.disabled).toBe(true);
        expect(problem(element)?.textContent).toContain('ratio.memory.keywords.too-many');
        type(element, eight, fixture);
        expect(save.disabled).toBe(false);
        expect(problem(element)).toBeNull();
      });

      it.each([['x'.repeat(41)], ['a'], ['Atlas, --']])('refuses the keyword field "%s" with the message for a bad keyword', (value) => {
        const { fixture, element } = openChange();
        type(element, value, fixture);

        expect((element.querySelector('.ratio-memory-save') as HTMLButtonElement).disabled).toBe(true);
        expect(problem(element)?.textContent).toContain('ratio.memory.keywords.bad-keyword');
      });

      it('shows no message while the field is empty, only a disabled Save', () => {
        const { fixture, element } = openChange();
        type(element, ' , ', fixture);

        expect((element.querySelector('.ratio-memory-save') as HTMLButtonElement).disabled).toBe(true);
        expect(problem(element)).toBeNull();
      });

      it('sends eight keywords of 40 characters at most', () => {
        const longest = 'y'.repeat(40);
        const { fixture, element } = openChange();
        type(element, eight.replace('eight', longest), fixture);
        (element.querySelector('.ratio-memory-save') as HTMLButtonElement).click();

        const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`);
        expect(request.request.body.keywords).toHaveLength(8);
        expect(request.request.body.keywords[7]).toBe(longest);
        request.flush(memoryOverview());
      });

      it('does not check keywords for an always-on kind', () => {
        const { fixture, element } = openChange();
        type(element, eight + ', nine', fixture);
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

    refused('.ratio-memory-withdraw');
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

  it.each(['Enter', ' '])('takes a repeating %j keydown away from the Delete button of a withdrawn item, a first press stays', (key) => {
    const { element } = render(memoryItem({ status: 'Withdrawn' }));

    expect(press(element, '.ratio-memory-delete', key, true)).toBe(true);
    expect(press(element, '.ratio-memory-delete', key, false)).toBe(false);
  });

  it('cancels a Space release on a button that writes whose Space went down elsewhere', () => {
    const { element } = render();
    const release = new KeyboardEvent('keyup', { key: ' ', bubbles: true, cancelable: true });

    element.querySelector('.ratio-memory-withdraw')!.dispatchEvent(release);

    expect(release.defaultPrevented).toBe(true);
  });

  it('shows the own sentence first and the version for the model below it, each labelled', () => {
    const { element } = render();

    const own = element.querySelector('.ratio-memory-original') as HTMLElement;
    const version = element.querySelector('.ratio-memory-version') as HTMLElement;
    expect(own.textContent).toContain('ratio.memory.original');
    expect(own.textContent).toContain('Kunden immer per Sie.');
    expect(version.textContent).toContain('ratio.memory.version');
    expect(version.querySelector('.ratio-memory-text')?.textContent?.trim()).toBe('Address customers formally.');
    expect(own.compareDocumentPosition(version) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it('keeps a space between each label and its sentence', () => {
    const { element } = render();
    const read = (selector: string) => element.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim();

    expect(read('.ratio-memory-version')).toBe('ratio.memory.version Address customers formally.');
    expect(read('.ratio-memory-original')).toMatch(/^ratio\.memory\.original \S/);
  });

  it('shares no id with the same card on the memory page, which can stand in the document at the same time', () => {
    const ids = (onPage: boolean): string[] => {
      const fixture = TestBed.createComponent(MemoryItemCardComponent);
      fixture.componentRef.setInput('item', memoryItem());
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
