// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { PromiseState } from '../../../../domain/models/promises/promise-state.interface';
import { PROMISES_URL, promiseState } from '../../../../testing/promise-fixtures.testing';
import { ratioTestProviders } from '../../../../testing/ratio-test-providers.testing';
import de from '../../../../../i18n/de.json';
import en from '../../../../../i18n/en.json';
import fr from '../../../../../i18n/fr.json';
import it_ from '../../../../../i18n/it.json';
import { PromiseReadingComponent } from './promise-reading.component';

const ON = { enabled: true, sinceUtc: '2026-12-29T08:00:00Z' };
const CATALOGUES: Readonly<Record<string, Readonly<Record<string, string>>>> = { de, en, fr, it: it_ };

describe('PromiseReadingComponent', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [PromiseReadingComponent], providers: [...ratioTestProviders()] });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function render(state: PromiseState | null = promiseState()) {
    const fixture = TestBed.createComponent(PromiseReadingComponent);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const request = http.expectOne({ method: 'GET', url: PROMISES_URL });
    if (state) request.flush(state);
    else request.flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const toggle = () => element.querySelector<HTMLInputElement>('#ratio-promise-switch')!;
    return { fixture, http, element, toggle };
  }

  it('is off by default and says what it does, sensitive messages included, before anything is sent', () => {
    const { element, toggle, http } = render();

    expect(toggle().checked).toBe(false);
    for (const key of ['explanation', 'sensitive', 'limits', 'off-explanation']) {
      expect(element.textContent).toContain(`ratio.memory.promises.${key}`);
    }
    expect(element.querySelector('#ratio-promise-since, #ratio-promise-last, #ratio-promise-halted')).toBeNull();
    expect(element.querySelector('#ratio-promise-zone')).not.toBeNull();
    http.expectNone((request) => request.method !== 'GET');
  });

  it('shows no switch when the state cannot be read, and still says what is sent', () => {
    const { element } = render(null);

    expect(element.querySelector('#ratio-promise-switch')).toBeNull();
    expect(element.querySelector('#ratio-promise-load-error')).not.toBeNull();
    expect(element.querySelector('#ratio-promise-sensitive')).not.toBeNull();
  });

  it('lets the offers of help be switched only while the search is on, and only on the answer', () => {
    const { fixture, http, element } = render(promiseState(ON));
    const offers = () => element.querySelector<HTMLInputElement>('#ratio-promise-offers-switch')!;

    expect(offers().checked).toBe(false);
    expect(offers().hasAttribute('aria-describedby')).toBe(false);
    expect(element.querySelector('#ratio-promise-offers-need-search')).toBeNull();
    offers().click();
    expect(offers().checked).toBe(false);
    http.expectOne({ method: 'POST', url: `${PROMISES_URL}/offers/on` }).flush(promiseState({ ...ON, offersEnabled: true, offerHint: { total: 4, wrong: 3 } }));
    fixture.detectChanges();

    expect(offers().checked).toBe(true);
    expect(element.querySelector('#ratio-promise-offers-hint')).not.toBeNull();
  });

  it('keeps the offers switch locked while the search is off and says when the offers stopped', () => {
    const { element } = render(promiseState({ offersHalted: true }));

    expect(element.querySelector<HTMLInputElement>('#ratio-promise-offers-switch')!.disabled).toBe(true);
    expect(element.querySelector('#ratio-promise-offers-switch')!.getAttribute('aria-describedby')).toBe('ratio-promise-offers-need-search');
    expect(element.querySelector('#ratio-promise-offers-need-search')).not.toBeNull();
    expect(element.querySelector('#ratio-promise-offers-halted')).not.toBeNull();
  });

  it('switches on with the click and moves only on the answer', () => {
    const { fixture, http, toggle } = render();

    toggle().click();
    expect(toggle().checked).toBe(false);
    http.expectOne({ method: 'POST', url: `${PROMISES_URL}/on` }).flush(promiseState(ON));
    fixture.detectChanges();

    expect(toggle().checked).toBe(true);
  });

  it('keeps the switch and says so when the change failed', () => {
    const { fixture, http, element, toggle } = render();

    toggle().click();
    http.expectOne(`${PROMISES_URL}/on`).flush(null, { status: 500, statusText: 'Server Error' });
    http.expectOne(PROMISES_URL).flush(promiseState());
    fixture.detectChanges();

    expect(toggle().checked).toBe(false);
    expect(element.querySelector('#ratio-promise-error')).not.toBeNull();
  });

  it('shows the last round with what was not kept and what is left', () => {
    const { element } = render(promiseState({ ...ON, lastRoundUtc: '2026-12-30T07:05:00Z', notKept: 2, leftForNextDay: 3 }));

    expect(element.querySelector('#ratio-promise-last')).not.toBeNull();
    expect(element.querySelector('#ratio-promise-not-kept')).not.toBeNull();
    expect(element.querySelector('#ratio-promise-left')).not.toBeNull();
  });

  it('says for how many messages the model gave no usable answer', () => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', { 'ratio.memory.promises.unanswered': 'ratio.memory.promises.unanswered {{count}}' }, true);
    translate.use('en');
    const { element } = render(promiseState({ ...ON, lastRoundUtc: '2026-12-30T07:05:00Z', unanswered: 3, notKept: 1 }));
    const said = element.querySelector('#ratio-promise-unanswered');

    expect(said?.textContent?.trim()).toBe('ratio.memory.promises.unanswered 3');
    expect(said?.previousElementSibling?.id).toBe('ratio-promise-last');
    expect(said?.nextElementSibling?.id).toBe('ratio-promise-not-kept');
    for (const catalogue of Object.values(CATALOGUES)) {
      expect(catalogue['ratio.memory.promises.unanswered']).toContain('{{count}}');
    }
  });

  it('says nothing about not kept or left while there is none', () => {
    const { element } = render(promiseState({ ...ON, lastRoundUtc: '2026-12-30T07:05:00Z' }));

    expect(element.querySelector('#ratio-promise-unanswered, #ratio-promise-not-kept, #ratio-promise-left, #ratio-promise-hint')).toBeNull();
  });

  it('advises to switch off, switches off with the button and leaves the focus on the switch', async () => {
    const { fixture, http, element, toggle } = render(promiseState({ ...ON, hint: { total: 6, wrong: 3 } }));

    document.body.appendChild(element);
    element.querySelector<HTMLButtonElement>('#ratio-promise-turn-off')!.click();
    http.expectOne({ method: 'POST', url: `${PROMISES_URL}/off` }).flush(promiseState());
    fixture.detectChanges();
    await fixture.whenStable();
    expect(document.activeElement?.id).toBe('ratio-promise-switch');
    element.remove();

    expect(toggle().checked).toBe(false);
    expect(element.querySelector('#ratio-promise-hint')).toBeNull();
  });

  it('says why it stopped after a halt', () => {
    const { element, toggle } = render(promiseState({ halted: true }));

    expect(toggle().checked).toBe(false);
    expect(element.querySelector('#ratio-promise-halted')).not.toBeNull();
  });

  it.each(Object.keys(CATALOGUES))('has its sentences without digits in %s', (language) => {
    const texts = Object.entries(CATALOGUES[language]).filter(([key]) => key.startsWith('ratio.memory.promises.') || key.startsWith('ratio.promises.'));

    expect(texts.length).toBeGreaterThanOrEqual(20);
    expect(texts.filter(([, text]) => text.trim() === '' || /\d/.test(text))).toEqual([]);
  });
});
