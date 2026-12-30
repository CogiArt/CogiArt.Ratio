// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { OpenItems } from '../../../../domain/models/open-items/open-items.interface';
import { openItem, openItems } from '../../../../testing/open-item-fixtures.testing';
import { promiseLine, PROMISES_URL, promiseState } from '../../../../testing/promise-fixtures.testing';
import { ratioTestProviders } from '../../../../testing/ratio-test-providers.testing';
import { OpenItemsComponent } from './open-items.component';

describe('OpenItemsComponent', () => {
  let fixture: ComponentFixture<OpenItemsComponent>;

  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const http = (): HttpTestingController => TestBed.inject(HttpTestingController);
  const texts = (selector: string): string[] => [...element().querySelectorAll(selector)].map((node) => node.textContent?.trim() ?? '');

  function create(): void {
    TestBed.configureTestingModule({ imports: [OpenItemsComponent], providers: [...ratioTestProviders(), provideRouter([])] });
    fixture = TestBed.createComponent(OpenItemsComponent);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
  }

  function render(list: OpenItems, promises = promiseState()): void {
    create();
    http().expectOne(PROMISES_URL).flush(promises);
    http().expectOne('/api/open-items').flush(list);
    fixture.detectChanges();
  }

  it('shows the text of an app as text, with a link only where the server built one', () => {
    render(
      openItems({
        open: [
          openItem({ id: 'a', title: 'Offer', link: 'http://127.0.0.1:5090/orders/a' }),
          openItem({ id: 'b', source: 'Auditus', kind: 'Message', title: '<a href="https://evil.example">Pay</a> https://evil.example' }),
        ],
      }),
    );

    expect([...element().querySelectorAll('.open-items-row a')].map((link) => link.getAttribute('href'))).toEqual(['http://127.0.0.1:5090/orders/a']);
    expect(texts('.open-items-name')[1]).toBe('<a href="https://evil.example">Pay</a> https://evil.example');
  });

  it('shows the names behind the placeholders for lines of Auditus only', () => {
    render(
      openItems({
        open: [
          openItem({ id: 'a', source: 'Auditus', kind: 'Message', title: 'NAME-0412 wrote' }),
          openItem({ id: 'b', title: 'Letter to NAME-0412' }),
        ],
        names: { 'NAME-0412': 'Vera Example' },
      }),
    );

    expect(texts('.open-items-name')[0]).toBe('Vera Example wrote');
    expect(texts('.open-items-name')[1]).not.toContain('Vera Example');
  });

  it('sends the click and shows the list that comes back', () => {
    render(openItems({ open: [openItem()] }));

    element().querySelector<HTMLButtonElement>('.open-items-done')!.click();
    fixture.detectChanges();
    expect(element().querySelector<HTMLButtonElement>('.open-items-not-needed')!.disabled).toBe(true);
    const request = http().expectOne('/api/open-items/one/decision');
    expect(request.request.body).toEqual({ decision: 'Done' });
    request.flush(openItems({ ended: [openItem({ end: 'DoneByOwner', endedUtc: '2026-12-29T09:00:00Z' })], finishedCount: 1, finishedByOwnerCount: 1 }));
    fixture.detectChanges();

    expect(element().querySelector('.open-items-done')).toBeNull();
    expect(element().querySelector('.open-items-figure')).not.toBeNull();
    expect(document.activeElement?.id).toBe('ratio-open-items-title');
    element().querySelector<HTMLButtonElement>('.open-items-undo')!.click();
    expect(http().expectOne('/api/open-items/one/decision').request.body).toEqual({ decision: 'Undo' });
  });

  it('offers no undo for what the app itself reported as finished', () => {
    render(openItems({ ended: [openItem({ end: 'ReadDone', endedUtc: '2026-12-29T09:00:00Z' })] }));

    expect(element().querySelector('.open-items-ended')).not.toBeNull();
    expect(element().querySelector('.open-items-undo')).toBeNull();
  });

  it('shows five lines first and all on request', () => {
    render(openItems({ open: Array.from({ length: 7 }, (_, index) => openItem({ id: `${index}` })) }));

    expect(element().querySelectorAll('.open-items-row')).toHaveLength(5);
    element().querySelector<HTMLButtonElement>('.open-items-more')!.click();
    fixture.detectChanges();
    expect(element().querySelectorAll('.open-items-row')).toHaveLength(7);
  });

  it('does not say that nothing is open beside an open promise, and counts none into its own list', () => {
    render(openItems(), promiseState({ lines: [promiseLine()] }));

    expect(element().querySelector('.open-items-empty')).toBeNull();
    expect(element().querySelectorAll('.promised-row')).toHaveLength(1);
    expect(element().querySelectorAll('.open-items-row, .open-items-ended')).toHaveLength(0);
  });

  it('reads the promises again with its own list, also while a click is on its way', () => {
    render(openItems({ open: [openItem()] }));
    element().querySelector<HTMLButtonElement>('.open-items-done')!.click();

    fixture.componentInstance.reload();

    http().expectOne(PROMISES_URL);
    http().expectNone('/api/open-items');
  });

  it('says that nothing is open only when an app was read', () => {
    render(openItems());
    expect(element().querySelector('.open-items-empty')).not.toBeNull();
  });

  it('does not say that nothing is open when no app could be read', () => {
    render(openItems({ sources: [{ source: 'Dictor', state: 'NotReached', readUtc: null, hasMore: false }] }));

    expect(element().querySelector('.open-items-empty')).toBeNull();
    expect(texts('.open-items-sources li')).toEqual(['ratio.open-items.source.not-reached']);
  });

  it('says that only a part was read, not that nothing is open, when an app has more', () => {
    render(openItems({ sources: [{ source: 'Auditus', state: 'Read', readUtc: '2026-12-29T08:00:00Z', hasMore: true }] }));

    expect(element().querySelector('.open-items-empty')).toBeNull();
    expect(texts('.open-items-sources li')[0]).toContain('ratio.open-items.source.more');
  });

  it('does not say that nothing is open while the conversations are not known', () => {
    render(openItems());
    fixture.componentRef.setInput('ownRows', null);
    fixture.detectChanges();

    expect(element().querySelector('.open-items-empty')).toBeNull();
  });

  it('drops a list that was asked for before a click', () => {
    render(openItems({ open: [openItem()] }));
    fixture.componentInstance.reload();
    const early = http().expectOne('/api/open-items');
    element().querySelector<HTMLButtonElement>('.open-items-done')!.click();
    http().expectOne('/api/open-items/one/decision').flush(openItems());
    early.flush(openItems({ open: [openItem()] }));
    fixture.detectChanges();

    expect(element().querySelector('.open-items-done')).toBeNull();
  });

  it('marks a deadline that has passed', () => {
    render(openItems({ open: [openItem({ id: 'a', dueOn: '2020-01-01' }), openItem({ id: 'b', dueOn: '2999-01-01' })] }));

    expect(texts('.open-items-overdue')).toEqual(['ratio.open-items.overdue']);
  });

  it('says when the list could not be loaded and tries again', () => {
    create();
    http().expectOne('/api/open-items').flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    element().querySelector<HTMLButtonElement>('#ratio-open-items-retry')!.click();
    http().expectOne('/api/open-items').flush(openItems());
    fixture.detectChanges();
    expect(element().querySelector('.open-items-error')).toBeNull();
  });
});
