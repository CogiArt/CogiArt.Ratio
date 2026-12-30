// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { HabitStore } from '../../../../application/memory/habit.store';
import { HabitState } from '../../../../domain/models/memory/habit-state.interface';
import { HABITS_URL, habitReading, habitState, memoryHabit } from '../../../../testing/habit-fixtures.testing';
import { ratioTestProviders } from '../../../../testing/ratio-test-providers.testing';
import { NewConversationQuestionService } from '../../../shared/new-conversation-question.service';
import { HabitReadingComponent } from './habit-reading.component';

const ON = { enabled: true, sinceUtc: '2026-12-29T08:00:00Z' };
const TEXTS = ['explanation', 'along', 'sensitive', 'retention', 'off-explanation'].map((name) => `ratio.memory.habits.reading.${name}`);

describe('HabitReadingComponent', () => {
  let confirmed: boolean;
  let questions: number;

  beforeEach(() => {
    confirmed = true;
    questions = 0;
    TestBed.configureTestingModule({
      imports: [HabitReadingComponent],
      providers: [
        ...ratioTestProviders(),
        HabitStore,
        { provide: NewConversationQuestionService, useValue: { askDeleteHabits: () => (questions++, Promise.resolve(confirmed)) } },
      ],
    });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function render(state: HabitState | null = habitState()) {
    const fixture = TestBed.createComponent(HabitReadingComponent);
    TestBed.inject(HabitStore).load();
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const request = http.expectOne({ method: 'GET', url: HABITS_URL });
    if (state) request.flush(state);
    else request.flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const toggle = () => element.querySelector<HTMLInputElement>('#ratio-habit-switch')!;
    const text = (selector: string) => element.querySelector(selector)?.textContent?.trim();
    const settle = async () => {
      await fixture.whenStable();
      fixture.detectChanges();
    };
    return { fixture, http, element, toggle, text, settle };
  }

  it('is off by default, says everything before it is switched on, and sends nothing without a click', () => {
    const { element, toggle, http, text } = render();

    expect(toggle().checked).toBe(false);
    TEXTS.forEach((key) => expect(element.textContent).toContain(key));
    expect(text('#ratio-habit-limits')).toContain('ratio.memory.habits.reading.limits');
    expect(text('#ratio-habit-receiver')).toContain('ratio.memory.weekly.receiver');
    expect(element.querySelector('#ratio-habit-since, #ratio-habit-last, #ratio-habit-never, #ratio-habit-stopped, #ratio-habit-delete')).toBeNull();
    http.expectNone((request) => request.method !== 'GET');
  });

  it('shows no switch when the state cannot be read, so it never claims to be off', () => {
    const { element } = render(null);

    expect(element.querySelector('#ratio-habit-switch')).toBeNull();
    expect(element.querySelector('#ratio-habit-load-error')).not.toBeNull();
    expect(element.textContent).toContain(TEXTS[0]);
  });

  it('switches on with the click and moves only on the answer', () => {
    const { fixture, http, toggle } = render();
    toggle().click();
    fixture.detectChanges();
    expect(toggle().checked).toBe(false);
    expect(toggle().disabled).toBe(true);

    http.expectOne({ method: 'POST', url: `${HABITS_URL}/on` }).flush(habitState(ON));
    fixture.detectChanges();

    expect(toggle().checked).toBe(true);
  });

  it.each([
    ['completed', habitReading(), 'last-completed', false],
    ['running', habitReading({ completed: false, running: true }), 'last-running', false],
    ['unfinished', habitReading({ completed: false }), 'last-ended', true],
  ])('says how the last reading ended: %s', (_, lastReading, key, failed) => {
    const { element, text } = render(habitState({ ...ON, lastReading }));

    expect(text('#ratio-habit-last')).toContain(`ratio.memory.habits.reading.${key}`);
    expect(element.querySelector('#ratio-habit-last')?.classList.contains('habit-error')).toBe(failed);
  });

  it('does not call a reading that switching off ended a failure', () => {
    const { element } = render(habitState({ lastReading: habitReading({ completed: false }) }));

    expect(element.querySelector('#ratio-habit-last')?.classList.contains('habit-error')).toBe(false);
  });

  it('says how many messages were left out and how many habits wait unseen, only when there are any', () => {
    const { element } = render(habitState({ ...ON, waiting: 2, lastReading: habitReading({ leftOut: 4 }) }));

    expect(element.querySelector('#ratio-habit-left-out')).not.toBeNull();
    expect(element.querySelector('#ratio-habit-waiting')).not.toBeNull();
  });

  it('says that it stopped itself', () => {
    expect(render(habitState({ stopped: true })).element.querySelector('#ratio-habit-stopped')).not.toBeNull();
  });

  it.each([
    ['shown', { habits: [memoryHabit()] }],
    ['waiting', { waiting: 1 }],
    ['declined', { declined: 1 }],
  ])('offers to delete while there are %s ones, and deletes after the question', async (_, state) => {
    const { http, element, settle } = render(habitState(state));
    element.querySelector<HTMLButtonElement>('#ratio-habit-delete')!.click();
    await settle();

    http.expectOne({ method: 'DELETE', url: HABITS_URL }).flush(habitState());
    await settle();

    expect(questions).toBe(1);
    expect(element.querySelector('#ratio-habit-delete')).toBeNull();
  });

  it('asks to delete after switching off, and keeps everything on a no', async () => {
    confirmed = false;
    const { http, toggle, settle } = render(habitState({ ...ON, waiting: 1 }));
    toggle().click();
    http.expectOne({ method: 'POST', url: `${HABITS_URL}/off` }).flush(habitState({ waiting: 1 }));
    await settle();

    expect(questions).toBe(1);
    http.expectNone({ method: 'DELETE', url: HABITS_URL });
  });

  it('says so when a change failed and reads the state again', () => {
    const { fixture, http, toggle, element } = render();
    toggle().click();
    http.expectOne(`${HABITS_URL}/on`).flush(null, { status: 500, statusText: 'Server Error' });
    http.expectOne({ method: 'GET', url: HABITS_URL }).flush(habitState());
    fixture.detectChanges();

    expect(element.querySelector('#ratio-habit-error')).not.toBeNull();
    expect(toggle().checked).toBe(false);
  });
});
