// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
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

  it('offers only Delete for a withdrawn item', () => {
    const { element } = render(memoryItem({ status: 'Withdrawn' }));

    expect(element.querySelector('.regista-memory-withdraw')).toBeNull();
    (element.querySelector('.regista-memory-delete') as HTMLButtonElement).click();
    const request = TestBed.inject(HttpTestingController).expectOne(`/api/memory/items/${ITEM_ID}`);
    expect(request.request.method).toBe('DELETE');
    request.flush(memoryOverview());
  });
});
