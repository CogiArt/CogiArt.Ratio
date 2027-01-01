// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The memory route keeps an open change when only the conversation it shows changes: it asks first, in both directions, stays on a
 * cancel with the typed text and the address, and goes on a discard, also for the browser's way back. The query parameter arrives at the
 * page through the real router. A change without an open editor asks nothing.
 */
import { Location } from '@angular/common';
import { HttpTestingController } from '@angular/common/http/testing';
import { provideLocationMocks } from '@angular/common/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { KcUnsavedInputService } from '@cogiart/common/core';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { routes } from '../../../app.routes';
import { provideSectionOutline } from '../../../application/shell/provide-section-outline';
import { AppPaths } from '../../../domain/constants/app-paths.constants';
import { MemoryGuess } from '../../../domain/models/memory/memory-guess.interface';
import { MemoryHabit } from '../../../domain/models/memory/memory-habit.interface';
import { HABITS_URL, habitState, memoryHabit } from '../../../testing/habit-fixtures.testing';
import { GUESSES_URL, LONG_TURNS_URL, longTurnState, memoryGuess } from '../../../testing/long-turn-fixtures.testing';
import { memoryCandidate, memoryOverview } from '../../../testing/memory-fixtures.testing';
import { PROMISES_URL, promiseState } from '../../../testing/promise-fixtures.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';

import { typeInto } from '../../../testing/typing.testing';

const TYPED = 'Half a sentence';

describe('the leave question when the memory page changes its conversation', () => {
  const settle = () => new Promise<void>((resolve) => setTimeout(resolve, 50));
  const dialogs = () => Array.from(document.querySelectorAll('kc-confirm-dialog'));
  let harness: RouterTestingHarness;
  let guesses: MemoryGuess[] = [];
  let habits: MemoryHabit[] = [];

  afterEach(async () => {
    guesses = [];
    habits = [];
    TestBed.inject(NgbModal).dismissAll();
    await settle();
  });

  async function start(url: string) {
    const memory = routes.flatMap((route) => route.children ?? []).find((route) => route.path === AppPaths.MEMORY)!;
    TestBed.configureTestingModule({
      providers: [
        ...ratioTestProviders(),
        provideSectionOutline(),
        provideRouter([memory, { path: 'elsewhere', children: [] }], withComponentInputBinding()),
        provideLocationMocks(),
      ],
    });
    harness = await RouterTestingHarness.create('/elsewhere');
    TestBed.inject(Router).setUpLocationChangeListener();
    await harness.navigateByUrl(url);
    serve();
  }

  function serve(): void {
    const http = TestBed.inject(HttpTestingController);
    http.match('/api/memory/vectors').forEach((request) => request.flush({ state: 'Ready', modelAvailable: true }));
    http.match(LONG_TURNS_URL).forEach((request) => request.flush(longTurnState()));
    http.match(HABITS_URL).forEach((request) => request.flush(habitState({ habits })));
    http.match(GUESSES_URL).forEach((request) => request.flush({ guesses }));
    http.match(PROMISES_URL).forEach((request) => request.flush(promiseState()));
    http.match('/api/memory/record').forEach((request) => request.flush({ count: 0, keptDays: 400 }));
    http.match('/api/memory').forEach((request) => request.flush(memoryOverview([], [memoryCandidate({ conversationId: 'c1' })])));
    harness.detectChanges();
  }

  const editor = () => harness.routeNativeElement!.querySelector('textarea.ratio-memory-edit');
  const url = () => TestBed.inject(Router).url;

  function openEditor(): void {
    harness.routeNativeElement!.querySelector<HTMLButtonElement>('.ratio-memory-change')!.click();
    harness.detectChanges();
    const area = editor() as HTMLTextAreaElement;
    area.value = TYPED;
    area.dispatchEvent(new Event('input', { bubbles: true }));
    harness.detectChanges();
  }

  const text = () => (editor() as HTMLTextAreaElement | null)?.value;
  const oneConversation = () => harness.routeNativeElement!.querySelector('#ratio-memory-show-all') !== null;

  async function press(selector: string): Promise<void> {
    (await vi.waitFor(() => {
      const button = dialogs()[0]?.querySelector<HTMLButtonElement>(selector);
      expect(button).toBeTruthy();
      return button as HTMLButtonElement;
    })).click();
  }

  it.each([
    { from: '/memory?from=c1', to: '/memory' },
    { from: '/memory', to: '/memory?from=c1' },
  ])('asks on the way from $from to $to and keeps the change on a cancel', async ({ from, to }) => {
    await start(from);
    openEditor();

    const leaving = TestBed.inject(Router).navigateByUrl(to);
    await press('.cancel-btn');

    expect(await leaving).toBe(false);
    harness.detectChanges();
    expect(url()).toBe(from);
    expect(text()).toBe(TYPED);
    expect(oneConversation()).toBe(from.includes('from='));

    const again = TestBed.inject(Router).navigateByUrl(to);
    await settle();
    await press('.btn-danger');

    expect(await again).toBe(true);
    harness.detectChanges();
    expect(url()).toBe(to);
    serve();
    expect(oneConversation()).toBe(to.includes('from='));
  });

  it('asks on the way back of the browser too', async () => {
    await start('/memory?from=c1');
    await harness.navigateByUrl('/memory');
    serve();
    openEditor();

    TestBed.inject(Location).back();
    await press('.cancel-btn');
    await settle();
    harness.detectChanges();

    expect(url()).toBe('/memory');
    expect(TestBed.inject(Location).path()).toBe('/memory');
    expect(text()).toBe(TYPED);
  });

  it('asks nothing without an open change', async () => {
    await start('/memory?from=c1');

    expect(await TestBed.inject(Router).navigateByUrl('/memory')).toBe(true);

    expect(dialogs()).toEqual([]);
  });

  it('leaves a guess that nobody touched without a question', async () => {
    guesses = [memoryGuess()];
    await start('/memory');

    expect(harness.routeNativeElement!.querySelector('.ratio-guess-matter')).not.toBeNull();
    expect(await TestBed.inject(Router).navigateByUrl('/elsewhere')).toBe(true);
    expect(dialogs()).toHaveLength(0);
  });

  it('leaves an untouched habit without a question and asks before an edited one is left', async () => {
    habits = [memoryHabit({ kind: 'Project', keywords: ['Rabatt'] })];
    await start('/memory');
    expect(await TestBed.inject(Router).navigateByUrl('/elsewhere')).toBe(true);
    expect(dialogs()).toHaveLength(0);

    await harness.navigateByUrl('/memory');
    serve();
    typeInto(harness.routeNativeElement!.querySelector<HTMLTextAreaElement>('.ratio-habit-text')!, TYPED);
    harness.detectChanges();
    const leaving = TestBed.inject(Router).navigateByUrl('/elsewhere');
    await press('.cancel-btn');

    expect(await leaving).toBe(false);
  });

  it('tells the other apps of a frame about keywords typed for a habit, also after its kind was changed and back', async () => {
    habits = [memoryHabit({ kind: 'Project', keywords: ['Rabatt'] })];
    await start('/memory');
    const unsaved = () => TestBed.inject(KcUnsavedInputService).state();
    const choose = (kind: string): void => {
      const select = harness.routeNativeElement!.querySelector<HTMLSelectElement>('.ratio-habit-kind')!;
      select.value = kind;
      select.dispatchEvent(new Event('change'));
      harness.detectChanges();
    };
    expect(unsaved()).toBeNull();

    typeInto(harness.routeNativeElement!.querySelector<HTMLTextAreaElement>('.ratio-habit-keywords')!, TYPED);
    choose('Preference');
    choose('Project');

    expect(unsaved()).toBe('input');
  });

  it('asks before an edited guess is left', async () => {
    guesses = [memoryGuess()];
    await start('/memory');
    typeInto(harness.routeNativeElement!.querySelector<HTMLTextAreaElement>('.ratio-guess-matter')!, TYPED);
    harness.detectChanges();

    const leaving = TestBed.inject(Router).navigateByUrl('/elsewhere');
    await press('.cancel-btn');

    expect(await leaving).toBe(false);
  });
});
