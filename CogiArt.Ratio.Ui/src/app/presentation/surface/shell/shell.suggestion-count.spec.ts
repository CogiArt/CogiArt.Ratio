// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController, TestRequest } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { KC_BACKGROUND_REQUEST, KcSessionRestrictionService } from '@cogiart/common/core';
import { KcElsewhereService } from '@cogiart/common/frame';
import { Subject } from 'rxjs';
import { MemoryService } from '../../../application/memory/memory.service';
import { EMPTY_RUN_MEMORY, LOOK_RECOUNT_INTERVAL_MS, MEMORY_PENDING } from '../../../domain/constants/memory.constants';
import { POLL_INTERVAL_MS } from '../../../domain/constants/run.constants';
import { RunMemory } from '../../../domain/models/memory/run-memory.interface';
import { conversationChannelProvider, fakeConversationChannel } from '../../../testing/conversation-channel.testing';
import { FakeSessionState } from '../../../testing/fake-session-state.testing';
import { memoryCandidate, memoryOverview } from '../../../testing/memory-fixtures.testing';
import { mountRatioApp, RatioApp } from '../../../testing/ratio-app.testing';
import { answeredRun, CURRENT_URL, RUN_A } from '../../../testing/run-fixtures.testing';
import { MainPageComponent } from '../../workplace/main/main-page.component';

const COUNT_URL = '/api/memory/waiting';
const POLL_MARGIN_MS = 200;

const http = (): HttpTestingController => TestBed.inject(HttpTestingController);
const counted = (): TestRequest[] => http().match(COUNT_URL);
const settle = async (app: RatioApp): Promise<void> => {
  app.fixture.detectChanges();
  await app.fixture.whenStable();
  app.fixture.detectChanges();
};
const shown = (app: RatioApp): string | null =>
  app.element.querySelector('#kc-frame-nav-memory .kc-frame-nav-count')?.textContent?.trim() ?? null;

async function answer(app: RatioApp, count: number): Promise<void> {
  const requests = counted();
  expect(requests.length).toBeGreaterThan(0);
  requests.filter((request) => !request.cancelled).forEach((request) => request.flush({ count }));
  await settle(app);
}

describe('ShellComponent, the number of waiting suggestions at the memory', () => {
  const channel = fakeConversationChannel();
  const looks = new Subject<void>();

  const mount = (session = new FakeSessionState('SignedIn'), url = '/settings'): Promise<RatioApp> =>
    mountRatioApp(session, url, [conversationChannelProvider(channel), { provide: KcElsewhereService, useValue: { looks, inFrame: false } }]);

  it('reads the number alone at the start, in the background, and shows it at the memory', async () => {
    const app = await mount();
    const [request] = counted();
    expect(request.request.method).toBe('GET');
    expect(request.request.context.get(KC_BACKGROUND_REQUEST)).toBe(true);
    request.flush({ count: 3 });
    await settle(app);
    expect(shown(app)).toBe('3');
    http().expectNone('/api/memory');
  });

  it('shows the waiting suggestions, the shown guesses and the shown habits as one sum, which an overview does not lose', async () => {
    const app = await mount();
    counted().forEach((request) => request.flush({ count: 2, guesses: 1, habits: 1 }));
    await settle(app);
    expect(shown(app)).toBe('4');

    TestBed.inject(MemoryService).counted(memoryOverview([], [memoryCandidate()]));
    await settle(app);
    expect(shown(app)).toBe('3');
  });

  it('shows nothing for no waiting suggestion', async () => {
    const app = await mount();
    await answer(app, 2);
    channel.cardSettled.next();
    await answer(app, 0);
    expect(shown(app)).toBeNull();
  });

  it('reads it again at once when another window says something, the window becomes visible and the main page says so', async () => {
    const app = await mount();
    await answer(app, 1);
    const events: (() => void)[] = [
      () => channel.accepted.next({ runId: '33333333-3333-3333-3333-333333333333', continuedRunId: null }),
      () => channel.cardWaiting.next(),
      () => channel.cardSettled.next(),
      () => channel.cleared.next(),
      () => document.dispatchEvent(new Event('visibilitychange')),
      () => (app.fixture.debugElement.query(By.directive(MainPageComponent)).componentInstance as MainPageComponent).suggested.emit(),
    ];
    for (const [index, event] of events.entries()) {
      event();
      await answer(app, index + 2);
      expect(shown(app)).toBe(String(index + 2));
    }
  });

  it('reads it again when the memory pass of a run of the main page is over', async () => {
    const app = await mount(new FakeSessionState('SignedIn'), '/ratio?conversation=current');
    const inState = (state: RunMemory['state']) => ({ ...answeredRun(RUN_A, 1), memory: { ...EMPTY_RUN_MEMORY, state } });
    const readRun = () => http().expectOne((request) => request.url === `/api/runs/${RUN_A}`);
    http().expectOne(CURRENT_URL).flush({ runIds: [RUN_A] });
    readRun().flush(inState(MEMORY_PENDING));
    await settle(app);
    await answer(app, 1);

    await new Promise((resolve) => setTimeout(resolve, POLL_INTERVAL_MS + POLL_MARGIN_MS));
    readRun().flush({ ...inState('Done'), messages: [] });
    await settle(app);
    await answer(app, 2);

    expect(shown(app)).toBe('2');
  });

  it('reads by the looks of a frame at most every half minute, and never over a read on its way', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    try {
      const app = await mount();
      await answer(app, 1);

      vi.advanceTimersByTime(LOOK_RECOUNT_INTERVAL_MS - 1);
      looks.next();
      expect(counted()).toEqual([]);

      channel.cardSettled.next();
      await answer(app, 2);
      vi.advanceTimersByTime(LOOK_RECOUNT_INTERVAL_MS - 1);
      looks.next();
      expect(counted()).toEqual([]);

      vi.advanceTimersByTime(1);
      looks.next();
      const [slow] = counted();
      vi.advanceTimersByTime(LOOK_RECOUNT_INTERVAL_MS * 3);
      looks.next();
      expect(counted()).toEqual([]);
      slow.flush({ count: 3 });
      await settle(app);
      expect(shown(app)).toBe('3');

      looks.next();
      await answer(app, 4);
      expect(shown(app)).toBe('4');
    } finally {
      vi.useRealTimers();
    }
  });

  it('follows every overview the memory answers with: read, decision and deletion', async () => {
    const app = await mount();
    await answer(app, 5);
    const memory = TestBed.inject(MemoryService);
    const overview = (candidates: number) => ({
      items: [],
      candidates: [
        ...Array.from({ length: candidates }, (_, index) => memoryCandidate({ id: `${index}` })),
        memoryCandidate({ id: 'rejected', status: 'Rejected' }),
      ],
      expired: [],
    });
    const steps = [
      { call: () => memory.overview(), url: '/api/memory', left: 4 },
      { call: () => memory.decide('a', 'Accept', null), url: '/api/memory/candidates/a/decision', left: 3 },
      { call: () => memory.decide('b', 'Reject', null), url: '/api/memory/candidates/b/decision', left: 2 },
      { call: () => memory.deleteCandidate('c'), url: '/api/memory/candidates/c', left: 1 },
      { call: () => memory.deleteItem('d'), url: '/api/memory/items/d', left: 0 },
    ];
    for (const { call, url, left } of steps) {
      call().subscribe();
      http().expectOne(url).flush(overview(left));
      await settle(app);
      expect(shown(app)).toBe(left === 0 ? null : String(left));
    }
  });

  it('keeps the last number when a read fails and drops an answer that arrives late', async () => {
    const app = await mount();
    await answer(app, 4);
    channel.cardSettled.next();
    counted()[0].flush('gone', { status: 500, statusText: 'Server Error' });
    await settle(app);
    expect(shown(app)).toBe('4');
    expect(app.element.querySelector('nav [role="alert"]')).toBeNull();

    channel.cardSettled.next();
    const [older] = counted();
    channel.cardSettled.next();
    await answer(app, 6);
    older.flush({ count: 9 });
    await settle(app);
    expect(shown(app)).toBe('6');
  });

  it('empties it when another window signs out, also against a read on its way', async () => {
    const app = await mount();
    counted().forEach((request) => request.flush({ count: 4, guesses: 1, habits: 1 }));
    await settle(app);
    expect(shown(app)).toBe('6');
    channel.cardSettled.next();
    const [onItsWay] = counted();
    channel.signedOut.next();
    onItsWay.flush({ count: 4, guesses: 1, habits: 1 });
    await settle(app);
    expect(TestBed.inject(MemoryService).openSuggestions()).toBe(0);
  });

  it('empties it when the session ends', async () => {
    const session = new FakeSessionState('SignedIn');
    const app = await mount(session);
    await answer(app, 4);
    session.set('SignedOut');
    await settle(app);
    expect(TestBed.inject(MemoryService).openSuggestions()).toBe(0);
  });

  it('asks nothing and shows nothing in a restricted session', async () => {
    const app = await mountRatioApp(new FakeSessionState('SignedIn'), '/settings', [
      { provide: KcSessionRestrictionService, useValue: { restricted: signal(true), set: () => undefined, setKind: () => undefined } },
    ]);
    await settle(app);
    expect(counted()).toEqual([]);
    expect(shown(app)).toBeNull();
  });
});
