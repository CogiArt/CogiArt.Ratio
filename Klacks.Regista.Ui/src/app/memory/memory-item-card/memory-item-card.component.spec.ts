// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import { ITEM_ID, memoryItem, memoryOverview } from '../../testing/memory-fixtures.testing';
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
    expect(request.request.body).toEqual({ text: 'Sieze Kundinnen und Kunden.' });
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
});
