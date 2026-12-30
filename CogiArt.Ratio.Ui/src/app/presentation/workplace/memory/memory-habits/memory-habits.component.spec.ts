// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import { HabitStore } from '../../../../application/memory/habit.store';
import { MemoryService } from '../../../../application/memory/memory.service';
import { MemoryOverview } from '../../../../domain/models/memory/memory-overview.interface';
import { HABIT_ID, HABITS_URL, habitState, memoryHabit } from '../../../../testing/habit-fixtures.testing';
import { memoryOverview } from '../../../../testing/memory-fixtures.testing';
import { ratioTestProviders } from '../../../../testing/ratio-test-providers.testing';
import { typeInto } from '../../../../testing/typing.testing';
import { MemoryHabitsComponent } from './memory-habits.component';

const YES_URL = `${HABITS_URL}/${HABIT_ID}/yes`;
const NO_URL = `${HABITS_URL}/${HABIT_ID}/no`;
const OTHER_ID = '88888888-8888-8888-8888-888888888888';

describe('MemoryHabitsComponent', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [MemoryHabitsComponent],
      providers: [...ratioTestProviders(), provideRouter([]), HabitStore],
    });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function render(habits = [memoryHabit()]) {
    const fixture = TestBed.createComponent(MemoryHabitsComponent);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne({ method: 'GET', url: HABITS_URL }).flush(habitState({ enabled: true, habits }));
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const field = () => element.querySelector<HTMLTextAreaElement>('.ratio-habit-text')!;
    const button = (selector: string) => element.querySelector<HTMLButtonElement>(selector)!;
    const press = (selector: string) => {
      button(selector).click();
      fixture.detectChanges();
    };
    const choose = (value: string) => {
      const select = element.querySelector<HTMLSelectElement>('.ratio-habit-kind')!;
      select.value = value;
      select.dispatchEvent(new Event('change'));
      fixture.detectChanges();
    };
    return { fixture, http, element, field, button, press, choose };
  }

  it('shows nothing while there is no habit', () => {
    expect(render([]).element.textContent?.trim()).toBe('');
  });

  it('asks with the sentence and shows every message it rests on with a link, and sends nothing by itself', async () => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', { 'ratio.memory.habits.question': 'My guess: {{sentence}} Remember?' });
    await firstValueFrom(translate.use('en'));
    const { element, http } = render();

    expect(element.querySelector('.ratio-habit-question')?.textContent).toBe('My guess: Gewährt normalerweise 5 Prozent. Remember?');
    expect([...element.querySelectorAll('.ratio-habit-message')].map((message) => message.textContent)).toEqual([
      'Kunde 1 bekommt 5 Prozent.',
      'Kunde 2 bekommt 5 Prozent.',
      'Kunde 3 bekommt 5 Prozent.',
    ]);
    expect(element.querySelector('.ratio-habit-link')?.getAttribute('href')).toBe('/ratio?conversation=conversation-1');
    expect(element.querySelector('.ratio-habit-dirty')).toBeNull();
    http.expectNone((request) => request.method !== 'GET');
  });

  it('on yes sends exactly the shown sentence, takes the habit away and hands on the overview', () => {
    const memory = TestBed.inject(MemoryService);
    const { fixture, http, element, press } = render();
    let kept: MemoryOverview | undefined;
    fixture.componentInstance.kept.subscribe((overview) => (kept = overview));
    expect(memory.openSuggestions()).toBe(1);

    press('.ratio-habit-yes');
    const request = http.expectOne({ method: 'POST', url: YES_URL });
    expect(request.request.body).toEqual({ text: 'Gewährt normalerweise 5 Prozent.', kind: 'Preference', textKind: 'Speech' });
    const overview = memoryOverview();
    request.flush(overview);
    http.expectOne(HABITS_URL).flush(habitState({ enabled: true }));
    fixture.detectChanges();

    expect(kept).toEqual(overview);
    expect(element.querySelector('ratio-habit-card')).toBeNull();
    expect(memory.shownGuesses()).toBe(0);
  });

  it('says that a pasted sentence was pasted and marks the card as changed', () => {
    const { fixture, http, element, field, press } = render();
    field().dispatchEvent(new InputEvent('beforeinput', { inputType: 'insertFromPaste' }));
    field().value = 'From elsewhere';
    field().dispatchEvent(new InputEvent('input', { inputType: 'insertFromPaste' }));
    fixture.detectChanges();
    expect(element.querySelector('.ratio-habit-dirty')).not.toBeNull();

    press('.ratio-habit-yes');

    expect(http.expectOne(YES_URL).request.body).toEqual({ text: 'From elsewhere', kind: 'Preference', textKind: 'Pasted' });
  });

  it('says that a typed sentence was typed', () => {
    const { fixture, http, field, press } = render();
    typeInto(field(), 'Gewährt meist 5 Prozent.');
    fixture.detectChanges();

    press('.ratio-habit-yes');

    expect(http.expectOne(YES_URL).request.body).toEqual({ text: 'Gewährt meist 5 Prozent.', kind: 'Preference', textKind: 'Speech' });
  });

  it('cannot be kept without a kind when none was proposed, nor with an empty sentence', () => {
    const { fixture, button, choose, field } = render([memoryHabit({ kind: null })]);
    expect(button('.ratio-habit-yes').disabled).toBe(true);

    choose('Rule');
    expect(button('.ratio-habit-yes').disabled).toBe(false);

    typeInto(field(), '  ');
    fixture.detectChanges();
    expect(button('.ratio-habit-yes').disabled).toBe(true);
  });

  it('offers no decision, and a project needs keywords', () => {
    const { fixture, http, element, button, choose, press } = render();
    expect([...element.querySelectorAll('.ratio-habit-kind option')].map((option) => option.getAttribute('value'))).toEqual(['Preference', 'Rule', 'Project']);

    choose('Project');
    expect(button('.ratio-habit-yes').disabled).toBe(true);
    typeInto(element.querySelector<HTMLTextAreaElement>('.ratio-habit-keywords')!, 'Rabatt, Kunden');
    fixture.detectChanges();
    press('.ratio-habit-yes');

    expect(http.expectOne(YES_URL).request.body).toMatchObject({ kind: 'Project', keywords: ['Rabatt', 'Kunden'] });
  });

  it('asks for the reason before a no is sent, and back sends nothing', () => {
    const { http, element, press } = render();
    press('.ratio-habit-no');
    http.expectNone(NO_URL);
    expect([...element.querySelectorAll('.ratio-habit-reason')].map((reason) => reason.getAttribute('data-reason'))).toEqual(['NotRight', 'NotWanted', 'TooPrivate']);
    expect(element.textContent).toContain('ratio.memory.habits.no-reason.hint');

    press('.ratio-habit-back');

    http.expectNone(NO_URL);
    expect(element.querySelector('.ratio-habit-yes')).not.toBeNull();
  });

  it('takes the second click of a double click for no answer', () => {
    const { fixture, http, element, press } = render();
    press('.ratio-habit-no');
    const again = () => new MouseEvent('click', { bubbles: true, detail: 2 });
    element.querySelector('[data-reason=NotRight]')!.dispatchEvent(again());
    element.querySelector('.ratio-habit-back')!.dispatchEvent(again());
    fixture.detectChanges();
    http.expectNone(NO_URL);
    expect(element.querySelector('.ratio-habit-reason')).not.toBeNull();

    press('.ratio-habit-back');
    element.querySelector('.ratio-habit-yes')!.dispatchEvent(again());
    http.expectNone(YES_URL);
  });

  it('puts the focus on the question for the reason, which the reasons name, and back on the no', async () => {
    const { fixture, element, press } = render();
    document.body.append(fixture.nativeElement as HTMLElement);
    press('.ratio-habit-no');
    await fixture.whenStable();
    const question = element.querySelector('.ratio-habit-why')!;
    expect(document.activeElement).toBe(question);
    expect(element.querySelector('.ratio-habit-reason')?.getAttribute('aria-describedby')).toBe(question.id);

    press('.ratio-habit-back');
    await fixture.whenStable();
    expect(document.activeElement).toBe(element.querySelector('.ratio-habit-no'));
  });

  it('keeps the card and reads the state again when a no failed', () => {
    const { fixture, http, element, press } = render();
    press('.ratio-habit-no');
    press('[data-reason=NotRight]');
    http.expectOne(NO_URL).flush(null, { status: 500, statusText: 'Server Error' });
    http.expectOne({ method: 'GET', url: HABITS_URL }).flush(habitState({ habits: [memoryHabit()] }));
    fixture.detectChanges();

    expect(element.querySelector('.ratio-habit-error')?.textContent).toContain('ratio.memory.error.failed');
  });

  it.each(['NotRight', 'NotWanted', 'TooPrivate'])('sends the no with the reason %s and shows the state the server answers', (reason) => {
    const { fixture, http, element, press } = render();
    press('.ratio-habit-no');
    press(`[data-reason=${reason}]`);

    const request = http.expectOne({ method: 'POST', url: NO_URL });
    expect(request.request.body).toEqual({ reason });
    request.flush(habitState({ stopped: reason === 'TooPrivate' }));
    fixture.detectChanges();

    expect(element.querySelector('ratio-habit-card')).toBeNull();
    expect(TestBed.inject(HabitStore).state()?.stopped).toBe(reason === 'TooPrivate');
  });

  it('says that a habit is gone when the yes meets a 404, and reads the state again', () => {
    const { fixture, http, element, press } = render();
    press('.ratio-habit-yes');
    http.expectOne(YES_URL).flush(null, { status: 404, statusText: 'Not Found' });
    http.expectOne(HABITS_URL).flush(habitState());
    fixture.detectChanges();

    expect(element.querySelector('#ratio-memory-habit-gone')).not.toBeNull();
    expect(element.querySelector('ratio-habit-card')).toBeNull();
  });

  it.each([
    [400, 'TextInvalid', 'ratio.memory.error.text-invalid'],
    [409, 'Duplicate', 'ratio.memory.error.duplicate'],
    [500, undefined, 'ratio.memory.error.failed'],
  ])('keeps the card and says why the yes was refused (%i %s)', (status, code, key) => {
    const { fixture, http, element, button, press } = render();
    press('.ratio-habit-yes');
    http.expectOne(YES_URL).flush({ code }, { status, statusText: 'Error' });
    fixture.detectChanges();

    expect(element.querySelector('.ratio-habit-error')?.textContent).toContain(key);
    expect(button('.ratio-habit-yes').disabled).toBe(false);
  });

  it('keeps the unsaved edit when another habit is answered', () => {
    const { fixture, http, field, press } = render([memoryHabit(), memoryHabit({ id: OTHER_ID, sentence: 'Schreibt kurz.' })]);
    typeInto(field(), 'Gewährt meist 5 Prozent.');
    fixture.detectChanges();

    press(`#ratio-habit-${OTHER_ID} .ratio-habit-no`);
    press(`#ratio-habit-${OTHER_ID} [data-reason=NotWanted]`);
    http.expectOne(`${HABITS_URL}/${OTHER_ID}/no`).flush(habitState({ habits: [memoryHabit()] }));
    fixture.detectChanges();

    expect(field().value).toBe('Gewährt meist 5 Prozent.');
  });

  it('reads the state anew when a later request overtook the answer to a no', () => {
    const { fixture, http, element, press } = render();
    press('.ratio-habit-no');
    press('[data-reason=NotRight]');
    TestBed.inject(HabitStore).load();
    const read = http.expectOne({ method: 'GET', url: HABITS_URL });
    http.expectOne(NO_URL).flush(habitState());
    read.flush(habitState({ habits: [memoryHabit()] }));
    http.expectOne({ method: 'GET', url: HABITS_URL }).flush(habitState());
    fixture.detectChanges();

    expect(element.querySelector('ratio-habit-card')).toBeNull();
  });
});
