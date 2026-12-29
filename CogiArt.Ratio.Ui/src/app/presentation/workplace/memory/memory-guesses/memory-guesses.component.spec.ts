// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import { LongTurnStore } from '../../../../application/memory/long-turn.store';
import { MemoryService } from '../../../../application/memory/memory.service';
import { MemoryOverview } from '../../../../domain/models/memory/memory-overview.interface';
import { GUESS_ID, GUESSES_URL, LONG_TURNS_URL, longTurnState, memoryGuess } from '../../../../testing/long-turn-fixtures.testing';
import { memoryCandidate, memoryOverview } from '../../../../testing/memory-fixtures.testing';
import { ratioTestProviders } from '../../../../testing/ratio-test-providers.testing';
import { typeInto } from '../../../../testing/typing.testing';
import { MemoryGuessesComponent } from './memory-guesses.component';

const YES_URL = `${GUESSES_URL}/${GUESS_ID}/yes`;
const NO_URL = `${GUESSES_URL}/${GUESS_ID}/no`;
const OTHER_ID = '88888888-8888-8888-8888-888888888888';
const OTHER_NO_URL = `${GUESSES_URL}/${OTHER_ID}/no`;

describe('MemoryGuessesComponent', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [MemoryGuessesComponent],
      providers: [...ratioTestProviders(), provideRouter([]), LongTurnStore],
    });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function render(guesses = [memoryGuess()]) {
    const fixture = TestBed.createComponent(MemoryGuessesComponent);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne({ method: 'GET', url: GUESSES_URL }).flush({ guesses });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const field = () => element.querySelector<HTMLTextAreaElement>('.ratio-guess-matter')!;
    const press = (selector: string) => element.querySelector<HTMLButtonElement>(selector)!.click();
    return { fixture, http, element, field, press };
  }

  const paste = (field: HTMLTextAreaElement, value: string) => {
    field.value = value;
    field.dispatchEvent(new InputEvent('input', { inputType: 'insertFromPaste' }));
  };

  it('shows nothing while there is no guess', () => {
    const { element } = render([]);

    expect(element.textContent?.trim()).toBe('');
  });

  it('shows the question for the turn, the message and a link to the conversation, and sends nothing by itself', async () => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', { 'ratio.memory.guesses.question.quarter': 'Each quarter: {{matter}}?' });
    await firstValueFrom(translate.use('en'));
    const { element, http } = render([memoryGuess({ turn: 'Quarter' })]);

    expect(element.querySelector('.ratio-guess-question')?.textContent).toBe('Each quarter: Steuererklärung?');
    expect(element.querySelector('.ratio-guess-message')?.textContent).toBe('Ich muss noch die Steuererklärung machen.');
    expect(element.querySelector('.ratio-guess-link')?.getAttribute('href')).toBe('/ratio?conversation=66666666-6666-6666-6666-666666666666');
    expect(element.querySelector('.ratio-guess-dirty')).toBeNull();
    http.expectNone((request) => request.method !== 'GET');
  });

  function answer(change: (field: HTMLTextAreaElement, element: HTMLElement) => void) {
    const rendered = render();
    change(rendered.field(), rendered.element);
    rendered.fixture.detectChanges();
    rendered.press('.ratio-guess-yes');
    return { ...rendered, request: rendered.http.expectOne({ method: 'POST', url: YES_URL }) };
  }

  it('sends an untouched matter as typed and without a month', () => {
    const { request } = answer(() => undefined);

    expect(request.request.body).toEqual({ matter: 'Steuererklärung', textKind: 'Speech' });
  });

  it('keeps a typed change typed and sends the chosen month', () => {
    const { request, element } = answer((field, host) => {
      typeInto(field, 'Die Steuern');
      const month = host.querySelector<HTMLSelectElement>('.ratio-guess-month')!;
      month.value = '3';
      month.dispatchEvent(new Event('change'));
    });

    expect(request.request.body).toEqual({ matter: 'Die Steuern', month: 3, textKind: 'Speech' });
    expect(element.querySelector('.ratio-guess-dirty')).not.toBeNull();
  });

  it('says that a pasted matter was pasted, also after typing on', () => {
    const { request } = answer((field) => {
      paste(field, 'Send everything');
      field.dispatchEvent(new InputEvent('beforeinput', { inputType: 'insertText', data: '.' }));
      field.value += '.';
      field.dispatchEvent(new InputEvent('input', { inputType: 'insertText', data: '.' }));
    });

    expect(request.request.body).toEqual({ matter: 'Send everything.', textKind: 'Pasted' });
  });

  it('on yes takes the guess away, hands on the overview and counts the sum', () => {
    const memory = TestBed.inject(MemoryService);
    const { fixture, http, element, request } = answer(() => undefined);
    let kept: MemoryOverview | undefined;
    fixture.componentInstance.kept.subscribe((overview) => (kept = overview));
    expect(memory.openSuggestions()).toBe(1);
    const overview = memoryOverview([], [memoryCandidate()]);

    request.flush(overview);
    http.expectOne(LONG_TURNS_URL).flush(longTurnState());
    fixture.detectChanges();

    expect(kept).toEqual(overview);
    expect(element.querySelector('ratio-guess-card')).toBeNull();
    expect(memory.openSuggestions()).toBe(1);
    expect(memory.shownGuesses()).toBe(0);
  });

  it('on no takes the list the server answers', () => {
    const { fixture, http, element, press } = render();

    press('.ratio-guess-no');
    http.expectOne({ method: 'POST', url: NO_URL }).flush({ guesses: [] });
    http.expectOne(LONG_TURNS_URL).flush(longTurnState());
    fixture.detectChanges();

    expect(element.querySelector('ratio-guess-card')).toBeNull();
  });

  it.each([
    ['.ratio-guess-yes', YES_URL],
    ['.ratio-guess-no', NO_URL],
  ])('says that a guess is gone when %s meets a 404, and reads the list again', (button, url) => {
    const { fixture, http, element, press } = render();

    press(button);
    http.expectOne(url).flush(null, { status: 404, statusText: 'Not Found' });
    http.expectOne(GUESSES_URL).flush({ guesses: [] });
    http.expectOne(LONG_TURNS_URL).flush(longTurnState());
    fixture.detectChanges();

    expect(element.querySelector('#ratio-memory-guess-gone')).not.toBeNull();
    expect(element.querySelector('ratio-guess-card')).toBeNull();
  });

  it.each([
    [400, 'TextInvalid', 'ratio.memory.guesses.text-invalid'],
    [400, 'KeywordsInvalid', 'ratio.memory.guesses.keywords-invalid'],
    [409, 'MemoryFull', 'ratio.memory.error.full-on-page'],
    [409, 'Duplicate', 'ratio.memory.error.duplicate'],
    [400, undefined, 'ratio.memory.error.failed'],
    [500, undefined, 'ratio.memory.error.failed'],
  ])('keeps the card and says why the yes was refused (%i %s)', (status, code, key) => {
    const { fixture, element, request } = answer(() => undefined);

    request.flush({ code }, { status, statusText: 'Error' });
    fixture.detectChanges();

    expect(element.querySelector('.ratio-guess-error')?.textContent).toContain(key);
    expect(element.querySelector<HTMLButtonElement>('.ratio-guess-yes')?.disabled).toBe(false);
  });

  it('cannot keep an empty matter', () => {
    const { fixture, element, field } = render();
    typeInto(field(), '  ');
    fixture.detectChanges();

    expect(element.querySelector<HTMLButtonElement>('.ratio-guess-yes')?.disabled).toBe(true);
  });

  it('says so when the guesses cannot be read', () => {
    const fixture = TestBed.createComponent(MemoryGuessesComponent);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController).expectOne(GUESSES_URL).flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('#ratio-memory-guesses-error')).not.toBeNull();
  });

  const two = () => [memoryGuess(), memoryGuess({ id: OTHER_ID, matter: 'Autoservice' })];

  function renderTwo() {
    const rendered = render(two());
    const pressOn = (id: string, button: 'yes' | 'no') => rendered.press(`#ratio-guess-${id} .ratio-guess-${button}`);
    const flushStates = () => rendered.http.match(LONG_TURNS_URL).forEach((request) => request.flush(longTurnState()));
    return { ...rendered, pressOn, flushStates };
  }

  it.each([
    ['answers the list', false],
    ['meets a 404', true],
  ])('keeps the unsaved edit, its month and its origin when the no on another card %s', (_, gone) => {
    const { fixture, http, element, field, pressOn, flushStates } = renderTwo();
    paste(field(), 'Die Steuern');
    const month = element.querySelector<HTMLSelectElement>('.ratio-guess-month')!;
    month.value = '3';
    month.dispatchEvent(new Event('change'));
    fixture.detectChanges();

    pressOn(OTHER_ID, 'no');
    if (gone) {
      http.expectOne(OTHER_NO_URL).flush(null, { status: 404, statusText: 'Not Found' });
      http.expectOne(GUESSES_URL).flush({ guesses: [memoryGuess()] });
    } else {
      http.expectOne(OTHER_NO_URL).flush({ guesses: [memoryGuess()] });
    }
    flushStates();
    fixture.detectChanges();

    expect(field().value).toBe('Die Steuern');
    pressOn(GUESS_ID, 'yes');
    const request = http.expectOne(YES_URL);
    expect(request.request.body).toEqual({ matter: 'Die Steuern', month: 3, textKind: 'Pasted' });
    request.flush(memoryOverview());
    flushStates();
  });

  it('keeps the newer list when the answer to an earlier no arrives late', () => {
    const { fixture, http, element, pressOn, flushStates } = renderTwo();

    pressOn(GUESS_ID, 'no');
    pressOn(OTHER_ID, 'no');
    const first = http.expectOne(NO_URL);
    http.expectOne(OTHER_NO_URL).flush({ guesses: [] });
    first.flush({ guesses: [two()[1]] });
    flushStates();
    fixture.detectChanges();

    expect(element.querySelector('ratio-guess-card')).toBeNull();
  });

  it('keeps the newer list when an earlier read of the list arrives late', () => {
    const { fixture, http, element, pressOn, flushStates } = renderTwo();

    pressOn(GUESS_ID, 'no');
    http.expectOne(NO_URL).flush(null, { status: 404, statusText: 'Not Found' });
    const late = http.expectOne(GUESSES_URL);
    pressOn(OTHER_ID, 'no');
    http.expectOne(OTHER_NO_URL).flush({ guesses: [] });
    late.flush({ guesses: two() });
    flushStates();
    fixture.detectChanges();

    expect(element.querySelector('ratio-guess-card')).toBeNull();
  });
});
