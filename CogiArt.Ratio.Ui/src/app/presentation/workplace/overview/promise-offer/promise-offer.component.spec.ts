// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { HelpRequestService } from '../../../../application/promises/help-request.service';
import { PromiseOffer } from '../../../../domain/models/promises/promise-offer.interface';
import { PROMISES_URL, promiseState } from '../../../../testing/promise-fixtures.testing';
import { ratioTestProviders } from '../../../../testing/ratio-test-providers.testing';
import { PromiseOfferComponent } from './promise-offer.component';

const OFFER_URL = `${PROMISES_URL}/offer`;
const ANSWER_URL = `${PROMISES_URL}/line/offer`;
const OFFER: PromiseOffer = { promiseId: 'line', matter: 'Write the offer', dueOn: null, saidUtc: '2026-12-01T09:00:00Z', quote: 'I will write it' };

describe('PromiseOfferComponent', () => {
  let fixture: ComponentFixture<PromiseOfferComponent>;

  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const http = (): HttpTestingController => TestBed.inject(HttpTestingController);
  const click = (id: string): void => element().querySelector<HTMLButtonElement>(id)!.click();

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [PromiseOfferComponent], providers: [...ratioTestProviders(), provideRouter([{ path: '**', children: [] }])] });
  });

  afterEach(() => http().verify());

  function render(offer: PromiseOffer | null): void {
    fixture = TestBed.createComponent(PromiseOfferComponent);
    fixture.detectChanges();
    const request = http().expectOne(OFFER_URL);
    expect(request.request.method).toBe('POST');
    request.flush({ offer });
    fixture.detectChanges();
  }

  it('shows nothing without an offer', () => {
    render(null);

    expect(element().textContent?.trim()).toBe('');
  });

  it('asks the one question with the date for something said long ago', () => {
    render(OFFER);

    expect(element().querySelector('#ratio-offer-question')?.textContent).toContain('ratio.help.question-date');
  });

  it('asks with the weekday for something said a few days ago', () => {
    render({ ...OFFER, saidUtc: new Date(Date.now() - 2 * 86_400_000).toISOString() });

    expect(element().querySelector('#ratio-offer-question')?.textContent).toContain('ratio.help.question-weekday');
  });

  it('opens the preview on yes, writes nothing and keeps the question', () => {
    render(OFFER);

    click('#ratio-offer-yes');
    fixture.detectChanges();

    expect(TestBed.inject(HelpRequestService).preview()?.promiseId).toBe('line');
    expect(element().querySelector('#ratio-offer-question')).not.toBeNull();
    http().expectNone(ANSWER_URL);
  });

  it('answers rather not and goes away without asking for help', () => {
    render(OFFER);

    click('#ratio-offer-no');
    const request = http().expectOne(ANSWER_URL);
    expect(request.request.body).toEqual({ answer: 'No' });
    request.flush(promiseState());
    fixture.detectChanges();

    expect(TestBed.inject(HelpRequestService).preview()).toBeNull();
    expect(element().textContent?.trim()).toBe('');
  });

  it('asks the server again when an answer is refused', () => {
    render(OFFER);

    click('#ratio-offer-no');
    http().expectOne(ANSWER_URL).flush(null, { status: 404, statusText: 'Not Found' });
    http().expectOne(OFFER_URL).flush({ offer: null });
    fixture.detectChanges();

    expect(element().querySelector('#ratio-offer-question')).toBeNull();
    expect(element().querySelector('.offer-error')).not.toBeNull();
  });
});
