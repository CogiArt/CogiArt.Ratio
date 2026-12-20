// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import { anchoredItem, ITEM_ID, memoryItem, memoryOverview } from '../../testing/memory-fixtures.testing';
import { registaTestProviders } from '../../testing/regista-test-providers.testing';
import { MemoryItemCardComponent } from './memory-item-card.component';

describe('MemoryItemCardComponent', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [MemoryItemCardComponent], providers: registaTestProviders() });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function render(item = memoryItem(), undo = false) {
    const fixture = TestBed.createComponent(MemoryItemCardComponent);
    fixture.componentRef.setInput('item', item);
    fixture.componentRef.setInput('undo', undo);
    fixture.detectChanges();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  it('shows the stored text with the original sentence and withdraws it, labelled Undo under a run', () => {
    const { element } = render(memoryItem(), true);

    expect(element.querySelector('.regista-memory-text')?.textContent).toContain('Address customers formally.');
    expect(element.querySelector('.regista-memory-original')?.textContent).toContain('Kunden immer per Sie.');
    const withdraw = element.querySelector('.regista-memory-withdraw') as HTMLButtonElement;
    expect(withdraw.textContent).toContain('regista.memory.undo');
    withdraw.click();

    const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}/withdraw`);
    expect(request.request.method).toBe('POST');
    request.flush(memoryOverview([memoryItem({ status: 'Withdrawn' })]));
  });

  it('names the card by its text and every button by its action and the card text', async () => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', {
      'regista.memory.action-for': '{{action}}: {{text}}',
      'regista.memory.change': 'Change',
      'regista.memory.withdraw': 'Withdraw',
      'regista.memory.undo': 'Undo',
      'regista.memory.delete': 'Delete',
      'regista.memory.save': 'Save',
      'regista.memory.cancel-edit': 'Cancel',
    });
    await firstValueFrom(translate.use('en'));
    const { fixture, element } = render();
    const card = element.querySelector('.regista-memory-card') as HTMLElement;

    expect(card.getAttribute('role')).toBe('group');
    expect(card.getAttribute('aria-label')).toBe('Address customers formally.');
    const labels = () => Array.from(element.querySelectorAll('button')).map((button) => button.getAttribute('aria-label'));
    expect(labels()).toEqual(['Change: Address customers formally.', 'Withdraw: Address customers formally.']);

    (element.querySelector('.regista-memory-change') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(labels()).toEqual(['Save: Address customers formally.', 'Cancel: Address customers formally.']);
    expect(render(memoryItem(), true).element.querySelector('.regista-memory-withdraw')?.getAttribute('aria-label')).toBe('Undo: Address customers formally.');
    expect(render(memoryItem({ status: 'Withdrawn' })).element.querySelector('.regista-memory-delete')?.getAttribute('aria-label')).toBe('Delete: Address customers formally.');
  });

  it('cancels the pending request when the card is destroyed', () => {
    const { fixture, element } = render(memoryItem(), true);
    (element.querySelector('.regista-memory-withdraw') as HTMLButtonElement).click();
    const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}/withdraw`);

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
    (element.querySelector('.regista-memory-withdraw') as HTMLButtonElement).click();

    TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}/withdraw`).flush({ code: 'NotAllowed' }, { status, statusText: 'Error' });
    expect(refused).toBe(reports);
  });

  it('changes an active item with the owner text as written', () => {
    const { fixture, element } = render();
    (element.querySelector('.regista-memory-change') as HTMLButtonElement).click();
    fixture.detectChanges();
    const edit = element.querySelector('.regista-memory-edit') as HTMLTextAreaElement;
    edit.value = 'Sieze Kundinnen und Kunden.';
    edit.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    (element.querySelector('.regista-memory-save') as HTMLButtonElement).click();

    const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ text: 'Sieze Kundinnen und Kunden.', kind: 'Rule' });
    request.flush(memoryOverview([memoryItem({ text: 'Sieze Kundinnen und Kunden.' })]));
  });

  it('counts the characters of the edit field against the limit and ties the count to the field', () => {
    const { fixture, element } = render();
    (element.querySelector('.regista-memory-change') as HTMLButtonElement).click();
    fixture.detectChanges();
    const edit = element.querySelector('.regista-memory-edit') as HTMLTextAreaElement;
    const counter = element.querySelector('.regista-memory-counter') as HTMLElement;

    expect(counter.textContent?.trim()).toBe('27 / 300');
    expect(edit.getAttribute('maxlength')).toBe('300');
    expect(edit.getAttribute('aria-describedby')).toContain(counter.id);
    edit.value = 'Short.';
    edit.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(counter.textContent?.trim()).toBe('6 / 300');
    expect(counter.hasAttribute('aria-live')).toBe(false);
  });

  it('offers only Delete for a withdrawn item', () => {
    const { element } = render(memoryItem({ status: 'Withdrawn' }));

    expect(element.querySelector('.regista-memory-withdraw')).toBeNull();
    (element.querySelector('.regista-memory-delete') as HTMLButtonElement).click();
    const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`);
    expect(request.request.method).toBe('DELETE');
    request.flush(memoryOverview());
  });

  it('shows the dates as year-month-day in every UI language', () => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('de', { 'regista.memory.created': 'Seit {{date}}', 'regista.memory.review': 'Prüfen am {{date}}' });
    translate.setTranslation('fr', { 'regista.memory.created': 'Depuis le {{date}}', 'regista.memory.review': 'À revoir le {{date}}' });
    translate.use('de');
    const { fixture, element } = render();

    expect(element.querySelector('.regista-memory-dates')?.textContent).toContain('Seit 2026-12-19');
    expect(element.querySelector('.regista-memory-dates')?.textContent).toContain('Prüfen am 2027-06-17');

    translate.use('fr');
    fixture.detectChanges();
    expect(element.querySelector('.regista-memory-dates')?.textContent).toContain('Depuis le 2026-12-19');
    expect(element.querySelector('.regista-memory-dates')?.textContent).toContain('À revoir le 2027-06-17');
  });

  describe('a full memory on a kind change', () => {
    function changeKindToRefusal(onPage: boolean) {
      const fixture = TestBed.createComponent(MemoryItemCardComponent);
      fixture.componentRef.setInput('item', anchoredItem());
      fixture.componentRef.setInput('onPage', onPage);
      fixture.detectChanges();
      const element = fixture.nativeElement as HTMLElement;
      (element.querySelector('.regista-memory-change') as HTMLButtonElement).click();
      fixture.detectChanges();
      const kind = element.querySelector('.regista-memory-kind-choice') as HTMLSelectElement;
      kind.value = 'Rule';
      kind.dispatchEvent(new Event('change'));
      fixture.detectChanges();
      (element.querySelector('.regista-memory-save') as HTMLButtonElement).click();
      TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`).flush({ code: 'MemoryFull' }, { status: 409, statusText: 'Conflict' });
      fixture.detectChanges();
      return element.querySelector('.regista-memory-error')?.textContent;
    }

    it('shows the text without the pointer to the memory page when the card stands on that page', () => {
      expect(changeKindToRefusal(true)).toContain('regista.memory.error.full-on-page');
    });

    it('shows the text that points to the memory page when the card stands under a run', () => {
      expect(changeKindToRefusal(false)).toMatch(/regista\.memory\.error\.full\s*$/);
    });
  });

  describe('kinds and keywords', () => {
    const field = (element: HTMLElement, selector: string) => element.querySelector(selector) as HTMLTextAreaElement & HTMLSelectElement;

    function openChange(item = anchoredItem()) {
      const rendered = render(item);
      (rendered.element.querySelector('.regista-memory-change') as HTMLButtonElement).click();
      rendered.fixture.detectChanges();
      return rendered;
    }

    function type(element: HTMLElement, value: string, fixture: { detectChanges: () => void }) {
      const target = field(element, '.regista-memory-keywords');
      target.value = value;
      target.dispatchEvent(new Event('input'));
      fixture.detectChanges();
    }

    it('shows the kind label and the keywords of an anchored item as one line, and no line for a rule', () => {
      const { element } = render(anchoredItem());

      expect(element.querySelector('.regista-memory-kind')?.textContent).toContain('regista.memory.kind.decision');
      expect(element.querySelector('.regista-memory-hint')?.textContent).toContain('Hosting, Hetzner');
      expect(render().element.querySelector('.regista-memory-hint')).toBeNull();
    });

    it('offers the four kinds and a keyword field prefilled with the keywords joined by a comma', () => {
      const { element } = openChange();

      const kind = field(element, '.regista-memory-kind-choice');
      expect(kind.classList.contains('form-control')).toBe(true);
      expect(Array.from(kind.options).map((option) => option.value)).toEqual(['Preference', 'Rule', 'Project', 'Decision']);
      expect(kind.value).toBe('Decision');
      expect(element.querySelector('.regista-memory-edit-label[for="' + kind.id + '"]')?.textContent).toContain('regista.memory.kind.label');
      expect(field(element, '.regista-memory-keywords').value).toBe('Hosting, Hetzner');
    });

    it('requires a keyword for an anchored kind and hides the field for an always-on kind', () => {
      const { fixture, element } = openChange();
      const save = element.querySelector('.regista-memory-save') as HTMLButtonElement;

      type(element, '\n , ', fixture);
      expect(save.disabled).toBe(true);
      type(element, 'Hosting', fixture);
      expect(save.disabled).toBe(false);
      const kind = field(element, '.regista-memory-kind-choice');
      kind.value = 'Preference';
      kind.dispatchEvent(new Event('change'));
      fixture.detectChanges();
      expect(element.querySelector('.regista-memory-keywords')).toBeNull();
      expect(save.disabled).toBe(false);
      expect(openChange(memoryItem()).element.querySelector('.regista-memory-keywords')).toBeNull();
    });

    it('sends the kind and the split keywords', () => {
      const { fixture, element } = openChange();
      type(element, 'Hosting,\n Hetzner Cloud , ,', fixture);
      (element.querySelector('.regista-memory-save') as HTMLButtonElement).click();

      const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`);
      expect(request.request.method).toBe('PUT');
      expect(request.request.body).toEqual({ text: 'Hosting stays with Hetzner.', kind: 'Decision', keywords: ['Hosting', 'Hetzner Cloud'] });
      request.flush(memoryOverview());
    });

    it('sends no keywords for an always-on result and moves a rule to a project only with keywords', () => {
      const { fixture, element } = openChange(memoryItem());
      const kind = field(element, '.regista-memory-kind-choice');
      kind.value = 'Project';
      kind.dispatchEvent(new Event('change'));
      fixture.detectChanges();
      const save = element.querySelector('.regista-memory-save') as HTMLButtonElement;
      expect(save.disabled).toBe(true);
      type(element, 'Atlas', fixture);
      save.click();

      const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`);
      expect(request.request.body).toEqual({ text: 'Address customers formally.', kind: 'Project', keywords: ['Atlas'] });
      request.flush(memoryOverview());
    });

    it('shows the refusal KeywordsInvalid with its text', () => {
      const { fixture, element } = openChange();
      (element.querySelector('.regista-memory-save') as HTMLButtonElement).click();
      TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`).flush({ code: 'KeywordsInvalid' }, { status: 400, statusText: 'Bad Request' });
      fixture.detectChanges();

      expect(element.querySelector('.regista-memory-error')?.textContent).toContain('regista.memory.error.keywords-invalid');
    });

    describe('accessibility of the keyword field', () => {
      const keywords = (element: HTMLElement) => element.querySelector('.regista-memory-keywords') as HTMLTextAreaElement;
      const describedBy = (element: HTMLElement) => (keywords(element).getAttribute('aria-describedby') ?? '').split(' ');

      it('is not invalid before anything went wrong and points to the hint', () => {
        const { element } = openChange();

        expect(keywords(element).hasAttribute('aria-invalid')).toBe(false);
        expect(describedBy(element)).toEqual([element.querySelector('.regista-memory-hint')?.id]);
      });

      it('is invalid and points to the limit message while a limit is broken', () => {
        const { fixture, element } = openChange();
        type(element, 'a, b, c, d, e, f, g, h, i', fixture);

        expect(keywords(element).getAttribute('aria-invalid')).toBe('true');
        const message = element.querySelector('#regista-memory-item-keywords-problem-' + ITEM_ID) as HTMLElement;
        expect(describedBy(element)).toContain(message.id);
        expect(describedBy(element)).toContain(element.querySelector('.regista-memory-hint')?.id);
      });

      it('is invalid and points to the error message after the refusal KeywordsInvalid, and not after another refusal', () => {
        const { fixture, element } = openChange();
        (element.querySelector('.regista-memory-save') as HTMLButtonElement).click();
        TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`).flush({ code: 'KeywordsInvalid' }, { status: 400, statusText: 'Bad Request' });
        fixture.detectChanges();

        const error = element.querySelector('.regista-memory-error') as HTMLElement;
        expect(error.id).not.toBe('');
        expect(keywords(element).getAttribute('aria-invalid')).toBe('true');
        expect(describedBy(element)).toContain(error.id);

        (element.querySelector('.regista-memory-save') as HTMLButtonElement).click();
        TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`).flush({ code: 'Duplicate' }, { status: 409, statusText: 'Conflict' });
        fixture.detectChanges();
        expect(keywords(element).hasAttribute('aria-invalid')).toBe(false);
        expect(describedBy(element)).toEqual([element.querySelector('.regista-memory-hint')?.id]);
      });
    });

    describe('keyword limits', () => {
      const problem = (element: HTMLElement) => element.querySelector('#regista-memory-item-keywords-problem-' + ITEM_ID);
      const eight = 'one, two, three, four, five, six, seven, eight';

      it('refuses a ninth keyword: Save stays disabled and the message stands at the field', () => {
        const { fixture, element } = openChange();
        const save = element.querySelector('.regista-memory-save') as HTMLButtonElement;

        expect(problem(element)).toBeNull();
        type(element, eight + ', nine', fixture);
        expect(save.disabled).toBe(true);
        expect(problem(element)?.textContent).toContain('regista.memory.keywords.too-many');
        type(element, eight, fixture);
        expect(save.disabled).toBe(false);
        expect(problem(element)).toBeNull();
      });

      it.each([['x'.repeat(41)], ['a'], ['Atlas, --']])('refuses the keyword field "%s" with the message for a bad keyword', (value) => {
        const { fixture, element } = openChange();
        type(element, value, fixture);

        expect((element.querySelector('.regista-memory-save') as HTMLButtonElement).disabled).toBe(true);
        expect(problem(element)?.textContent).toContain('regista.memory.keywords.bad-keyword');
      });

      it('shows no message while the field is empty, only a disabled Save', () => {
        const { fixture, element } = openChange();
        type(element, ' , ', fixture);

        expect((element.querySelector('.regista-memory-save') as HTMLButtonElement).disabled).toBe(true);
        expect(problem(element)).toBeNull();
      });

      it('sends eight keywords of 40 characters at most', () => {
        const longest = 'y'.repeat(40);
        const { fixture, element } = openChange();
        type(element, eight.replace('eight', longest), fixture);
        (element.querySelector('.regista-memory-save') as HTMLButtonElement).click();

        const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`);
        expect(request.request.body.keywords).toHaveLength(8);
        expect(request.request.body.keywords[7]).toBe(longest);
        request.flush(memoryOverview());
      });

      it('does not check keywords for an always-on kind', () => {
        const { fixture, element } = openChange();
        type(element, eight + ', nine', fixture);
        const kind = field(element, '.regista-memory-kind-choice');
        kind.value = 'Rule';
        kind.dispatchEvent(new Event('change'));
        fixture.detectChanges();

        expect((element.querySelector('.regista-memory-save') as HTMLButtonElement).disabled).toBe(false);
        expect(problem(element)).toBeNull();
      });
    });
  });
});
