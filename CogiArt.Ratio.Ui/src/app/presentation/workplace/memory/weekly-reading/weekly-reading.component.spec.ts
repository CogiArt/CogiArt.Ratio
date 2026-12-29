// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import { LongTurnStore } from '../../../../application/memory/long-turn.store';
import { MemoryService } from '../../../../application/memory/memory.service';
import { LongTurnState } from '../../../../domain/models/memory/long-turn-state.interface';
import { GUESSES_URL, LONG_TURNS_URL, longTurnReading, longTurnState } from '../../../../testing/long-turn-fixtures.testing';
import { ratioTestProviders } from '../../../../testing/ratio-test-providers.testing';
import { NewConversationQuestionService } from '../../../shared/new-conversation-question.service';
import { WeeklyReadingComponent } from './weekly-reading.component';

const SOME_GUESSES = { shown: 1, waiting: 1, declined: 1 };
const ON = { enabled: true, sinceUtc: '2026-12-29T08:00:00Z' };

describe('WeeklyReadingComponent', () => {
  let confirmed: boolean;
  let questions: number;

  beforeEach(() => {
    confirmed = true;
    questions = 0;
    TestBed.configureTestingModule({
      imports: [WeeklyReadingComponent],
      providers: [
        ...ratioTestProviders(),
        LongTurnStore,
        { provide: NewConversationQuestionService, useValue: { askDeleteGuesses: () => (questions++, Promise.resolve(confirmed)) } },
      ],
    });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function render(state: LongTurnState | null = longTurnState()) {
    const fixture = TestBed.createComponent(WeeklyReadingComponent);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const request = http.expectOne({ method: 'GET', url: LONG_TURNS_URL });
    if (state) request.flush(state);
    else request.flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const toggle = () => element.querySelector<HTMLInputElement>('#ratio-weekly-switch')!;
    const text = (selector: string) => element.querySelector(selector)?.textContent?.trim();
    return { fixture, http, element, toggle, text };
  }

  it('is off by default, says what it does before it is switched on, and sends nothing without a click', () => {
    const { element, toggle, http, text } = render();

    expect(toggle().checked).toBe(false);
    expect(element.textContent).toContain('ratio.memory.weekly.explanation');
    expect(element.textContent).toContain('ratio.memory.weekly.off-explanation');
    expect(element.textContent).toContain('ratio.memory.weekly.retention');
    expect(text('#ratio-weekly-receiver')).toContain('ratio.memory.weekly.receiver');
    expect(element.querySelector('#ratio-weekly-since, #ratio-weekly-zone, #ratio-weekly-last, #ratio-weekly-delete')).toBeNull();
    http.expectNone((request) => request.method !== 'GET');
  });

  it('offers to delete while only declined guesses are kept', () => {
    const { element } = render(longTurnState({ counts: { shown: 0, waiting: 0, declined: 1 } }));

    expect(element.querySelector('#ratio-weekly-delete')).not.toBeNull();
  });

  it('says nothing about left-out messages when the limit left none out', () => {
    const { element } = render(longTurnState({ ...ON, lastReading: longTurnReading({ leftOutByLimit: 0 }) }));

    expect(element.querySelector('#ratio-weekly-last')).not.toBeNull();
    expect(element.querySelector('#ratio-weekly-left-out')).toBeNull();
  });

  it('says so when no model is set up', () => {
    expect(render(longTurnState({ receiver: null })).text('#ratio-weekly-receiver')).toContain('ratio.memory.weekly.no-receiver');
  });

  it('shows no switch when the state cannot be read, so it never claims to be off', () => {
    const { element } = render(null);

    expect(element.querySelector('#ratio-weekly-switch')).toBeNull();
    expect(element.querySelector('#ratio-weekly-load-error')).not.toBeNull();
    expect(element.textContent).toContain('ratio.memory.weekly.explanation');
  });

  it('switches on with the click and moves only on the answer', () => {
    const { fixture, http, toggle, text } = render();

    toggle().click();
    expect(toggle().checked).toBe(false);
    fixture.detectChanges();
    expect(toggle().disabled).toBe(true);
    http.expectOne({ method: 'POST', url: `${LONG_TURNS_URL}/on` }).flush(longTurnState(ON));
    fixture.detectChanges();

    expect(toggle().checked).toBe(true);
    expect(text('#ratio-weekly-since')).toContain('ratio.memory.weekly.since');
    expect(text('#ratio-weekly-never')).toBe('ratio.memory.weekly.never');
    expect(text('#ratio-weekly-zone')).toContain('ratio.memory.weekly.zone');
  });

  it('stays where the server is when switching fails, and says so', () => {
    const { fixture, http, element, toggle } = render();

    toggle().click();
    http.expectOne(`${LONG_TURNS_URL}/on`).flush(null, { status: 500, statusText: 'Server Error' });
    http.expectOne({ method: 'GET', url: LONG_TURNS_URL }).flush(longTurnState());
    fixture.detectChanges();

    expect(toggle().checked).toBe(false);
    expect(element.querySelector('#ratio-weekly-error')).not.toBeNull();
  });

  async function switchOff(counts = SOME_GUESSES) {
    const rendered = render(longTurnState({ ...ON, counts }));
    rendered.toggle().click();
    rendered.http.expectOne({ method: 'POST', url: `${LONG_TURNS_URL}/off` }).flush(longTurnState({ counts }));
    await Promise.resolve();
    return rendered;
  }

  it('offers to delete the guesses after switching off, and deletes them on yes', async () => {
    const { fixture, http, element, toggle } = await switchOff();

    expect(questions).toBe(1);
    http.expectOne({ method: 'DELETE', url: GUESSES_URL }).flush(longTurnState());
    fixture.detectChanges();
    expect(toggle().checked).toBe(false);
    expect(element.querySelector('#ratio-weekly-delete')).toBeNull();
  });

  it('keeps the guesses when the offer is declined', async () => {
    confirmed = false;
    const { fixture, http, element } = await switchOff();

    http.expectNone({ method: 'DELETE', url: GUESSES_URL });
    fixture.detectChanges();
    expect(element.querySelector('#ratio-weekly-delete')).not.toBeNull();
  });

  it('offers nothing when there is no guess', async () => {
    await switchOff({ shown: 0, waiting: 0, declined: 0 });

    expect(questions).toBe(0);
  });

  it('deletes all guesses with its button after the question, and the number at the navigation follows', async () => {
    const memory = TestBed.inject(MemoryService);
    memory.heardGuesses(1);
    const { http, element } = render(longTurnState({ counts: SOME_GUESSES }));

    element.querySelector<HTMLButtonElement>('#ratio-weekly-delete')!.click();
    await Promise.resolve();
    http.expectOne({ method: 'DELETE', url: GUESSES_URL }).flush(longTurnState());

    expect(memory.openSuggestions()).toBe(0);
  });

  it.each([
    ['Running', 'running', 'ratio-weekly-text'],
    ['Completed', 'completed', 'ratio-weekly-text'],
    ['Failed', 'failed', 'ratio-weekly-error'],
    ['Cancelled', 'cancelled', 'ratio-weekly-text'],
    ['Interrupted', 'interrupted', 'ratio-weekly-error'],
  ] as const)('tells the last reading %s in words, with what the limit left out', async (outcome, word, look) => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', {
      'ratio.memory.weekly.last': 'Last: {{outcome}}',
      'ratio.memory.weekly.left-out': 'Left out: {{count}}',
      [`ratio.memory.weekly.outcome.${word}`]: word,
    });
    await firstValueFrom(translate.use('en'));
    const { element, text } = render(longTurnState({ ...ON, lastReading: longTurnReading({ outcome, leftOutByLimit: 7 }) }));

    expect(text('#ratio-weekly-last')).toBe(`Last: ${word}`);
    expect(element.querySelector('#ratio-weekly-last')?.className).toBe(look);
    expect(text('#ratio-weekly-left-out')).toBe('Left out: 7');
  });

  it('calls a reading that still says running cancelled once the switch is off', async () => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', { 'ratio.memory.weekly.last': 'Last: {{outcome}}', 'ratio.memory.weekly.outcome.cancelled': 'cancelled' });
    await firstValueFrom(translate.use('en'));
    const { text } = render(longTurnState({ lastReading: longTurnReading({ outcome: 'Running' }) }));

    expect(text('#ratio-weekly-last')).toBe('Last: cancelled');
  });
});
