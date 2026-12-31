// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { APPROVE, AWAITING_CONFIRMATION, CARD_HOLD_MS, CARD_EXPIRY_RECHECK_MS, CARD_EXPIRY_REREAD_DELAY_MS, ERROR_BUSY_KEY, ERROR_CARD_WAITING_KEY, ERROR_FAILED_KEY, POLL_INTERVAL_MS, POLL_RETRIES, STOPPED } from '../../domain/constants/run.constants';
import { EMPTY_RUN_MEMORY, MEMORY_LATE, MEMORY_NOT_NOTED, MEMORY_PENDING } from '../../domain/constants/memory.constants';
import { RunMemory } from '../../domain/models/memory/run-memory.interface';
import { activeItem, ITEM_ID, memoryItem } from '../../testing/memory-fixtures.testing';
import { answeredRun, CARD_A, CARD_B, CLOSE_URL, CURRENT_URL, RUN_A, RUN_B, RUN_C, waitingRun, workingRun } from '../../testing/run-fixtures.testing';
import { conversationChannelProvider, fakeConversationChannel } from '../../testing/conversation-channel.testing';
import { hostedShellHost } from '../../testing/shell-host.testing';
import { RunConversationService } from './run-conversation.service';

describe('the conversation of a page', () => {
  let conversation: RunConversationService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), RunConversationService] });
    conversation = TestBed.inject(RunConversationService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  const ids = () => conversation.runs().map((run) => run.id);
  const read = (id: string) => http.expectOne((request) => request.url === '/api/runs/' + id);
  const current = () => http.expectOne(CURRENT_URL);
  const gone = { status: 404, statusText: 'Not Found' };

  describe('the line or collecting card of the conversation', () => {
    const withMemory = (id: string, sequence: number, memory: Partial<RunMemory>) => ({
      ...answeredRun(id, sequence),
      memory: { ...EMPTY_RUN_MEMORY, ...memory },
    });
    const holding = () => withMemory(RUN_A, 1, { state: 'Done', dose: 'Many', doseCount: 6 });

    it('reads the holding run once when a later memory pass is over', () => {
      vi.useFakeTimers();
      conversation.append(holding());
      conversation.append(withMemory(RUN_B, 2, { state: MEMORY_PENDING }));

      vi.advanceTimersByTime(POLL_INTERVAL_MS);
      read(RUN_B).flush({ ...withMemory(RUN_B, 2, { state: 'Done' }), messages: [] });
      read(RUN_A).flush({ ...holding(), messages: [], memory: { ...holding().memory, doseCount: 5 } });
      vi.advanceTimersByTime(POLL_INTERVAL_MS);

      expect(conversation.runs()[0].memory.doseCount).toBe(5);
    });

    it('counts up once when a memory pass is over, not while it runs', () => {
      vi.useFakeTimers();
      conversation.append(withMemory(RUN_B, 2, { state: MEMORY_PENDING }));
      expect(conversation.memoryRevision()).toBe(0);

      vi.advanceTimersByTime(POLL_INTERVAL_MS);
      read(RUN_B).flush({ ...withMemory(RUN_B, 2, { state: MEMORY_PENDING }), messages: [] });
      expect(conversation.memoryRevision()).toBe(0);
      vi.advanceTimersByTime(POLL_INTERVAL_MS);
      read(RUN_B).flush({ ...withMemory(RUN_B, 2, { state: 'Done' }), messages: [] });

      expect(conversation.memoryRevision()).toBe(1);
    });

    it('counts up when a restore brings runs from elsewhere, not when it brings none', () => {
      conversation.restore();
      current().flush({ runIds: [] });
      expect(conversation.memoryRevision()).toBe(0);

      conversation.restore();
      current().flush({ runIds: [RUN_A] });
      read(RUN_A).flush(answeredRun(RUN_A, 1));

      expect(conversation.memoryRevision()).toBe(1);
    });

    it('counts up when a memory part is read again, as after a refused card', () => {
      conversation.append(holding());

      conversation.reloadMemory(RUN_A);
      read(RUN_A).flush({ ...holding(), messages: [] });

      expect(conversation.memoryRevision()).toBe(1);
    });

    it('reads a run that has only this part again when the page returns', () => {
      conversation.append(holding());
      conversation.append(withMemory(RUN_B, 2, { state: 'Done' }));

      conversation.reloadShownMemory();

      read(RUN_A).flush({ ...holding(), messages: [] });
    });
  });

  describe('a memory line above a shown card', () => {
    const live = () => conversation.canDecide(conversation.runs().at(-1)!);
    const show = (memory: Partial<RunMemory> = {}) => {
      conversation.append({ ...answeredRun(RUN_A, 1), memory: { ...EMPTY_RUN_MEMORY, ...memory } });
      conversation.append(waitingRun(RUN_B, 2, CARD_B));
      vi.advanceTimersByTime(CARD_HOLD_MS);
    };
    const reload = (memory: Partial<RunMemory>) => {
      conversation.reloadMemory(RUN_A);
      read(RUN_A).flush({ ...answeredRun(RUN_A, 1), messages: [], memory: { ...EMPTY_RUN_MEMORY, ...memory } });
    };

    beforeEach(() => vi.useFakeTimers());

    it.each<[string, Partial<RunMemory>]>([
      ['the state', { state: MEMORY_NOT_NOTED }],
      ['incomplete', { incomplete: true }],
      ['capReached', { capReached: true }],
      ['commandDiscarded', { commandDiscarded: true }],
      ['checkFailed', { checkFailed: true }],
      ['selectionCapped', { selectionCapped: true }],
      ['pastedKeywordsSkipped', { pastedKeywordsSkipped: true }],
      ['searchSentenceUsed', { searchSentenceUsed: true }],
      ['the applied items', { activeItems: [activeItem()] }],
    ])('holds the buttons when %s changes', (_name, memory) => {
      show();
      expect(live()).toBe(true);

      reload(memory);

      expect(live()).toBe(false);
    });

    it('holds the buttons when the line that nothing could be checked leaves a run above for a later one', () => {
      conversation.append({ ...answeredRun(RUN_A, 1), memory: { ...EMPTY_RUN_MEMORY, state: MEMORY_NOT_NOTED, checkFailed: true } });
      conversation.append(waitingRun(RUN_B, 2, CARD_B));
      conversation.append(answeredRun('later', 3));
      vi.advanceTimersByTime(CARD_HOLD_MS);
      const waiting = () => conversation.runs()[1];
      expect(conversation.canDecide(waiting())).toBe(true);

      conversation.reloadMemory('later');
      read('later').flush({ ...answeredRun('later', 3), messages: [], memory: { ...EMPTY_RUN_MEMORY, state: MEMORY_NOT_NOTED, checkFailed: true } });

      expect(conversation.canDecide(waiting())).toBe(false);
    });

    it('holds the buttons when a contradiction hint appears under a stored item', () => {
      show({ stored: [memoryItem()] });

      reload({ stored: [memoryItem()], mayContradict: [{ storedItemId: ITEM_ID, oldItemId: ITEM_ID, oldText: 'old' }] });

      expect(live()).toBe(false);
    });

    it('leaves the buttons live when a read brings the same memory part', () => {
      show({ state: MEMORY_NOT_NOTED });

      reload({ state: MEMORY_NOT_NOTED });

      expect(live()).toBe(true);
    });

    it('holds the buttons when the memory check fails and the late line appears', () => {
      show({ state: MEMORY_PENDING });
      vi.advanceTimersByTime(POLL_INTERVAL_MS - CARD_HOLD_MS);
      for (let attempt = 0; attempt < POLL_RETRIES; attempt++) {
        read(RUN_A).error(new ProgressEvent('offline'));
        vi.advanceTimersByTime(2 * POLL_INTERVAL_MS);
      }
      expect(live()).toBe(true);

      read(RUN_A).error(new ProgressEvent('offline'));

      expect(conversation.runs()[0].memory.state).toBe(MEMORY_LATE);
      expect(live()).toBe(false);
    });

    it('holds the buttons when a lapse notice appears or leaves above the card, and only then', () => {
      show();

      conversation.markLapsed(RUN_B);
      expect(live()).toBe(true);
      conversation.clearLapsed(RUN_A);
      expect(live()).toBe(true);

      conversation.markLapsed(RUN_A);
      expect(live()).toBe(false);
      vi.advanceTimersByTime(CARD_HOLD_MS);
      conversation.markLapsed(RUN_A);
      expect(live()).toBe(true);

      conversation.clearLapsed(RUN_A);
      expect(live()).toBe(false);
    });
  });

  describe('a card that newly appears', () => {
    const live = () => conversation.canDecide(conversation.runs().at(-1)!);
    const expectHeldForAMoment = () => {
      expect(conversation.runs().at(-1)!.pending.length).toBe(1);
      expect(live()).toBe(false);
      conversation.decide(conversation.runs().at(-1)!, conversation.runs().at(-1)!.pending[0], APPROVE);
      vi.advanceTimersByTime(CARD_HOLD_MS - 1);
      expect(live()).toBe(false);
      vi.advanceTimersByTime(1);
      expect(live()).toBe(true);
    };

    beforeEach(() => vi.useFakeTimers());

    it('is held when a first read appends it', () => {
      conversation.append(waitingRun(RUN_A, 1, CARD_A));

      expectHeldForAMoment();
    });

    it('is held when it answers the own request', () => {
      conversation.send([], () => undefined);
      http.expectOne('/api/runs').flush(waitingRun(RUN_A, 1, CARD_A));

      expectHeldForAMoment();
    });

    it('is held when a poll brings it', () => {
      conversation.append(workingRun(RUN_A, 1));
      vi.advanceTimersByTime(POLL_INTERVAL_MS);
      read(RUN_A).flush({ ...waitingRun(RUN_A, 1, CARD_A), messages: [] });

      expectHeldForAMoment();
    });

    it('is held when it follows a decided card', () => {
      conversation.append(waitingRun(RUN_A, 1, CARD_A));
      vi.advanceTimersByTime(CARD_HOLD_MS);
      const run = conversation.runs()[0];
      conversation.decide(run, run.pending[0], APPROVE);
      http.expectOne((request) => request.method === 'POST').flush(waitingRun(RUN_A, 1, CARD_B));

      expectHeldForAMoment();
    });
  });

  describe('a sign-out', () => {
    it('empties the conversation at once and lets no late answer bring it back', () => {
      vi.useFakeTimers();
      conversation.append(workingRun(RUN_A, 1));
      conversation.append(answeredRun(RUN_B, 2));
      vi.advanceTimersByTime(POLL_INTERVAL_MS);
      const poll = read(RUN_A);
      conversation.send([], () => undefined);
      const sending = http.expectOne('/api/runs');
      conversation.restore();
      const asked = current();

      conversation.reset();

      expect(ids()).toEqual([]);
      expect([poll.cancelled, sending.cancelled, asked.cancelled]).toEqual([true, true, true]);
      expect([conversation.busy(), conversation.restoring(), conversation.held(), conversation.errorKey()]).toEqual([false, false, false, null]);
      vi.advanceTimersByTime(10_000);
    });
  });

  describe('cancel', () => {
    it('takes the open run, not a finished one', () => {
      conversation.runs.set([answeredRun(RUN_A, 1), waitingRun(RUN_B, 2, CARD_B)]);

      conversation.cancel();

      http.expectOne('/api/runs/' + RUN_B + '/cancel').flush(answeredRun(RUN_B, 2));
    });

    it('takes the newest open run over an older one whose card is stale in this window', () => {
      conversation.runs.set([waitingRun(RUN_A, 1, CARD_A), workingRun(RUN_B, 2)]);

      conversation.cancel();

      http.expectOne('/api/runs/' + RUN_B + '/cancel').flush(answeredRun(RUN_B, 2));
    });
  });

  describe('a request refused because a confirmation card waits', () => {
    const refused = (): void => {
      conversation.send([], () => undefined);
      http.expectOne('/api/runs').flush({ code: 'ConfirmationWaiting', waitingRunId: RUN_A }, { status: 409, statusText: 'Conflict' });
    };

    it('brings the waiting run in, holds its card and says why', () => {
      vi.useFakeTimers();
      let accepted = false;
      conversation.send([], () => (accepted = true));
      http.expectOne('/api/runs').flush({ code: 'ConfirmationWaiting', waitingRunId: RUN_A }, { status: 409, statusText: 'Conflict' });
      current().flush({ runIds: [RUN_A] });
      read(RUN_A).flush(waitingRun(RUN_A, 1));

      expect(accepted).toBe(false);
      expect(ids()).toEqual([RUN_A]);
      expect(conversation.errorKey()).toBe(ERROR_CARD_WAITING_KEY);
      expect(conversation.canDecide(conversation.runs()[0])).toBe(false);
    });

    it('takes the hint back once the card is gone', () => {
      refused();
      current().flush({ runIds: [RUN_A] });
      read(RUN_A).flush(waitingRun(RUN_A, 1));
      conversation.cancel();
      conversation.errorKey.set(ERROR_CARD_WAITING_KEY);
      http.expectOne('/api/runs/' + RUN_A + '/cancel').flush({ ...answeredRun(RUN_A, 1), status: STOPPED });

      expect(conversation.errorKey()).toBeNull();
    });
  });

  describe('a card that runs out', () => {
    const expiring = (milliseconds: number) => {
      const run = waitingRun(RUN_A, 1);
      return { ...run, pending: [{ ...run.pending[0], expiresUtc: new Date(Date.now() + milliseconds).toISOString() }] };
    };

    it('is read again then, so the page is not left locked', () => {
      vi.useFakeTimers();
      conversation.append(expiring(60_000));
      TestBed.tick();
      vi.advanceTimersByTime(60_000);
      http.expectNone((request) => request.url === '/api/runs/' + RUN_A);
      vi.advanceTimersByTime(CARD_EXPIRY_REREAD_DELAY_MS);

      read(RUN_A).flush({ ...answeredRun(RUN_A, 1), status: STOPPED });

      expect(conversation.waiting()).toBe(false);
    });

    it('is read again at a slow pace while the server still calls it waiting, so a fast clock here does not leave it open', () => {
      vi.useFakeTimers();
      const run = expiring(1_000);
      conversation.append(run);
      TestBed.tick();
      vi.advanceTimersByTime(1_000 + CARD_EXPIRY_REREAD_DELAY_MS);
      read(RUN_A).flush(run);
      TestBed.tick();
      vi.advanceTimersByTime(CARD_EXPIRY_RECHECK_MS - 1);
      http.expectNone((request) => request.url === '/api/runs/' + RUN_A);
      vi.advanceTimersByTime(1);

      read(RUN_A).flush({ ...answeredRun(RUN_A, 1), status: STOPPED });

      expect(conversation.waiting()).toBe(false);
    });
  });

  describe('a card that runs out while the server cannot be read', () => {
    it('is read again later, so it does not stay open', async () => {
      vi.useFakeTimers();
      const run = waitingRun(RUN_A, 1);
      conversation.append({ ...run, pending: [{ ...run.pending[0], expiresUtc: new Date(Date.now() + 1_000).toISOString() }] });
      TestBed.tick();
      await vi.advanceTimersByTimeAsync(1_000 + CARD_EXPIRY_REREAD_DELAY_MS);
      for (let attempt = 0; attempt <= POLL_RETRIES; attempt++) {
        read(RUN_A).flush({}, { status: 500, statusText: 'Server Error' });
        await vi.advanceTimersByTimeAsync(POLL_INTERVAL_MS);
      }
      TestBed.tick();
      await vi.advanceTimersByTimeAsync(CARD_EXPIRY_RECHECK_MS);

      read(RUN_A).flush({ ...answeredRun(RUN_A, 1), status: STOPPED });

      expect(conversation.waiting()).toBe(false);
    });
  });

  describe('order', () => {
    it('keeps the run order when a run is read late', () => {
      conversation.append(answeredRun(RUN_B, 2));
      conversation.append(answeredRun(RUN_A, 1));
      conversation.append(answeredRun(RUN_B, 2));

      expect(ids()).toEqual([RUN_A, RUN_B]);
    });
  });

  describe('a run the server no longer knows', () => {
    it('stops instead of staying at work when the read after a stalled poll answers 404', async () => {
      vi.useFakeTimers();
      conversation.append(workingRun(RUN_A, 1));
      for (let attempt = 0; attempt <= 3; attempt++) {
        await vi.advanceTimersByTimeAsync(2000);
        read(RUN_A).flush({}, { status: 500, statusText: 'Server Error' });
      }

      conversation.resume();
      read(RUN_A).flush({}, gone);
      conversation.resume();

      expect(conversation.runs()[0].status).toBe(STOPPED);
    });
  });

  describe('restore', () => {
    it('reads the current conversation into an empty page, in run order', () => {
      conversation.restore();
      current().flush({ runIds: [RUN_A, RUN_B] });
      read(RUN_B).flush(waitingRun(RUN_B, 2));
      read(RUN_A).flush(answeredRun(RUN_A, 1));

      expect(ids()).toEqual([RUN_A, RUN_B]);
    });

    it('leaves the page as it is when there is no current conversation', () => {
      conversation.append(answeredRun(RUN_A, 1));

      conversation.restore();
      current().flush(null, { status: 204, statusText: 'No Content' });

      expect(ids()).toEqual([RUN_A]);
    });

    it('adds only what is missing and keeps the decision traces', () => {
      conversation.append(answeredRun(RUN_B, 2));
      conversation.decisions.set({ [RUN_B]: [{ afterMessage: 1, decision: APPROVE, app: 'Dictor', tool: 'create_draft' }] });

      conversation.restore();
      current().flush({ runIds: [RUN_A, RUN_B] });
      read(RUN_A).flush(answeredRun(RUN_A, 1));

      expect(ids()).toEqual([RUN_A, RUN_B]);
      expect(conversation.decisions()[RUN_B].length).toBe(1);
    });

    it('replaces a finished conversation by another one', () => {
      conversation.append(answeredRun(RUN_B, 2));

      conversation.restore();
      current().flush({ runIds: [RUN_A] });
      read(RUN_A).flush(waitingRun(RUN_A, 1));

      expect(ids()).toEqual([RUN_A]);
    });

    it('never drops a waiting card for another conversation', () => {
      conversation.append(waitingRun(RUN_A, 1));

      conversation.restore();
      current().flush({ runIds: [RUN_B] });
      read(RUN_B).flush(answeredRun(RUN_B, 2));
      read(RUN_A).flush(waitingRun(RUN_A, 1));

      expect(ids()).toEqual([RUN_A, RUN_B]);
    });

    it('reads a shown waiting run again, so a decision made elsewhere is seen', () => {
      conversation.append(waitingRun(RUN_A, 1));

      conversation.restore();
      current().flush({ runIds: [RUN_A] });
      read(RUN_A).flush({ ...answeredRun(RUN_A, 1), messages: [], messageCount: 1 });

      expect(conversation.waiting()).toBe(false);
      expect(conversation.runs()[0].messages.length).toBe(1);
    });

    it('drops an answer that arrives after the owner started over', () => {
      conversation.append(answeredRun(RUN_A, 1));
      conversation.restore();
      conversation.close();
      current().flush({ runIds: [RUN_A] });
      http.expectOne(CLOSE_URL).flush(null, { status: 204, statusText: 'No Content' });

      expect(ids()).toEqual([]);
    });

    it('retries a read that failed for a moment', async () => {
      vi.useFakeTimers();
      conversation.restore();
      current().flush({}, { status: 500, statusText: 'Server Error' });
      await vi.advanceTimersByTimeAsync(1000);
      current().flush({ runIds: [RUN_A] });
      read(RUN_A).flush({}, { status: 0, statusText: 'Unknown Error' });
      await vi.advanceTimersByTimeAsync(1000);
      read(RUN_A).flush(waitingRun(RUN_A, 1));

      expect(ids()).toEqual([RUN_A]);
    });
  });

  describe('a decision answered with 404', () => {
    it('reads the run again and keeps the cards that still wait', () => {
      vi.useFakeTimers();
      const first = waitingRun(RUN_A, 1, CARD_A);
      const both = { ...first, pending: [first.pending[0], { ...first.pending[0], id: CARD_B }] };
      conversation.append(both);
      vi.advanceTimersByTime(CARD_HOLD_MS);

      conversation.decide(both, both.pending[0], APPROVE);
      http.expectOne('/api/runs/' + RUN_A + '/confirmations/' + CARD_A).flush({}, gone);
      read(RUN_A).flush({ ...first, pending: [both.pending[1]] });

      expect(conversation.runs()[0].pending.map((pending) => pending.id)).toEqual([CARD_B]);
      expect(conversation.runs()[0].status).toBe(AWAITING_CONFIRMATION);
    });

    it('ends as stopped when the run itself is gone', () => {
      vi.useFakeTimers();
      conversation.append(waitingRun(RUN_A, 1));
      vi.advanceTimersByTime(CARD_HOLD_MS);
      const run = conversation.runs()[0];

      conversation.decide(run, run.pending[0], APPROVE);
      http.expectOne('/api/runs/' + RUN_A + '/confirmations/' + CARD_A).flush({}, gone);
      read(RUN_A).flush({}, gone);

      expect(conversation.runs()[0].status).toBe(STOPPED);
      expect(conversation.runs()[0].pending).toEqual([]);
    });
  });

  it('never puts an older waiting view over a final one', () => {
    conversation.append(waitingRun(RUN_A, 1));
    conversation.restore();
    current().flush({ runIds: [RUN_A] });
    const stale = read(RUN_A);
    conversation.cancel();
    http.expectOne('/api/runs/' + RUN_A + '/cancel').flush({ ...answeredRun(RUN_A, 1), status: STOPPED });

    stale.flush({ ...waitingRun(RUN_A, 1), messages: [] });

    expect(conversation.runs()[0].status).toBe(STOPPED);
    expect(conversation.runs()[0].pending).toEqual([]);
  });

  it('lists an accepted run once when it is already shown', () => {
    const accepted = vi.fn();
    conversation.send([], accepted);
    conversation.append(answeredRun(RUN_C, 3));

    http.expectOne('/api/runs').flush(answeredRun(RUN_C, 3));

    expect(ids()).toEqual([RUN_C]);
    expect(accepted).toHaveBeenCalled();
  });

  describe('a restore dropped by a send that failed', () => {
    const busy = { status: 409, statusText: 'Conflict' };

    it('is repeated when the send failed before its answer', () => {
      conversation.restore();
      const first = current();
      conversation.send([], () => undefined);
      http.expectOne('/api/runs').flush({}, busy);
      first.flush({ runIds: [RUN_A] });
      read(RUN_A).flush(answeredRun(RUN_A, 1));

      current().flush({ runIds: [RUN_A] });
      read(RUN_A).flush(answeredRun(RUN_A, 1));

      expect(ids()).toEqual([RUN_A]);
      expect(conversation.errorKey()).toBe(ERROR_BUSY_KEY);
    });

    it('is repeated when its answer arrived before the send failed', () => {
      conversation.restore();
      conversation.send([], () => undefined);
      const sending = http.expectOne('/api/runs');
      current().flush(null, { status: 204, statusText: 'No Content' });

      sending.flush({}, busy);
      current().flush({ runIds: [RUN_A] });
      read(RUN_A).flush(answeredRun(RUN_A, 1));

      expect(ids()).toEqual([RUN_A]);
    });
  });

  it('asks for the current conversation before it calls an empty page cleared', () => {
    const done = vi.fn();
    conversation.restore();
    current().flush(null, { status: 204, statusText: 'No Content' });

    conversation.close([], done);
    current().flush({ runIds: [RUN_A] });
    read(RUN_A).flush(answeredRun(RUN_A, 1));

    expect(ids()).toEqual([RUN_A]);
    expect(done).not.toHaveBeenCalled();
  });

  describe('after another window started a new conversation', () => {
    it('drops finished and cancelled runs, keeps the waiting one, and the next send does not continue a closed one', () => {
      conversation.append(waitingRun(RUN_A, 1, CARD_A));
      conversation.append(waitingRun(RUN_B, 2, CARD_B));
      conversation.append(answeredRun(RUN_C, 3));

      conversation.forgetClosed();
      read(RUN_A).flush(waitingRun(RUN_A, 1, CARD_A));
      read(RUN_B).flush({ ...answeredRun(RUN_B, 2), status: STOPPED });

      expect(ids()).toEqual([RUN_A]);
    });

    it('starts a new subject', () => {
      conversation.append(answeredRun(RUN_C, 3));

      conversation.forgetClosed();
      conversation.send([], () => undefined);

      const request = http.expectOne('/api/runs');
      expect(request.request.body.continueRunId ?? null).toBeNull();
      request.flush(answeredRun(RUN_A, 4));
    });
  });

  describe('the block on the buttons', () => {
    afterEach(() => vi.useRealTimers());

    it('comes when a finished run below a card is removed', () => {
      vi.useFakeTimers();
      conversation.append(waitingRun(RUN_A, 1));
      conversation.append(answeredRun(RUN_B, 2));

      conversation.dropSettled();

      const run = conversation.runs()[0];
      expect(conversation.canDecide(run)).toBe(false);
      conversation.decide(run, run.pending[0], APPROVE);
      http.expectNone('/api/runs/' + RUN_A + '/confirmations/' + CARD_A);
    });

    it('comes when a memory re-read adds a card above', () => {
      vi.useFakeTimers();
      conversation.append(answeredRun(RUN_A, 1));
      conversation.append(waitingRun(RUN_B, 2));

      conversation.reloadMemory(RUN_A);
      const fresh = answeredRun(RUN_A, 1);
      read(RUN_A).flush({ ...fresh, memory: { ...fresh.memory, offered: [{}] } });

      expect(conversation.canDecide(conversation.runs()[1])).toBe(false);
    });

    it('comes for a card a restore brings into a page without cards', () => {
      vi.useFakeTimers();
      conversation.restore();
      current().flush({ runIds: [RUN_A] });
      read(RUN_A).flush(waitingRun(RUN_A, 1));

      expect(conversation.canDecide(conversation.runs()[0])).toBe(false);
      vi.advanceTimersByTime(CARD_HOLD_MS);
      expect(conversation.canDecide(conversation.runs()[0])).toBe(true);
    });

    it('comes for a new card a re-read brings', () => {
      vi.useFakeTimers();
      conversation.append(waitingRun(RUN_A, 1, CARD_A));
      vi.advanceTimersByTime(CARD_HOLD_MS);
      const run = conversation.runs()[0];
      conversation.decide(run, run.pending[0], APPROVE);
      http.expectOne('/api/runs/' + RUN_A + '/confirmations/' + CARD_A).flush({}, gone);
      read(RUN_A).flush(waitingRun(RUN_A, 1, CARD_B));

      expect(conversation.canDecide(conversation.runs()[0])).toBe(false);
    });

    it('comes for a card the read of a broken-off poll brings', async () => {
      vi.useFakeTimers();
      conversation.append(workingRun(RUN_A, 1));
      for (let attempt = 0; attempt <= 3; attempt++) {
        await vi.advanceTimersByTimeAsync(2000);
        read(RUN_A).flush({}, { status: 500, statusText: 'Server Error' });
      }

      conversation.resume();
      read(RUN_A).flush({ ...waitingRun(RUN_A, 1), messages: [] });

      expect(conversation.canDecide(conversation.runs()[0])).toBe(false);
    });

    it('does not come for a new run below a card', () => {
      vi.useFakeTimers();
      conversation.append(waitingRun(RUN_A, 1));
      vi.advanceTimersByTime(CARD_HOLD_MS);
      conversation.append(answeredRun(RUN_B, 2));

      expect(conversation.canDecide(conversation.runs()[0])).toBe(true);
    });
  });

  it('drops a current answer that was asked for before a send was accepted', () => {
    conversation.send([], () => undefined);
    const sending = http.expectOne('/api/runs');
    conversation.restore();
    const asked = current();
    sending.flush(answeredRun(RUN_C, 3));

    asked.flush({ runIds: [RUN_A] });
    read(RUN_A).flush(answeredRun(RUN_A, 1));

    expect(ids()).toEqual([RUN_C]);
  });

  it('says so when the current conversation cannot be read, and takes the message back after it could', async () => {
    vi.useFakeTimers();
    conversation.restore();
    for (let attempt = 0; attempt <= 3; attempt++) {
      current().flush({}, { status: 500, statusText: 'Server Error' });
      await vi.advanceTimersByTimeAsync(1000);
    }
    expect(conversation.errorKey()).toBe(ERROR_FAILED_KEY);

    conversation.restore();
    current().flush(null, { status: 204, statusText: 'No Content' });

    expect(conversation.errorKey()).toBeNull();
  });

  describe('close', () => {
    it('names the shown runs and clears them once the server took it', () => {
      conversation.append(answeredRun(RUN_A, 1));
      conversation.append(waitingRun(RUN_B, 2));
      const done = vi.fn();

      conversation.close([], done);
      const request = http.expectOne(CLOSE_URL);
      expect(request.request.body).toEqual({ runIds: [RUN_A, RUN_B] });
      expect(ids()).toEqual([RUN_A, RUN_B]);
      request.flush(null, { status: 204, statusText: 'No Content' });

      expect(ids()).toEqual([]);
      expect(done).toHaveBeenCalledWith([RUN_A, RUN_B]);
    });

    it('keeps the conversation and says why when a run still works (409)', () => {
      conversation.append(answeredRun(RUN_A, 1));
      const done = vi.fn();

      conversation.close([], done);
      http.expectOne(CLOSE_URL).flush({}, { status: 409, statusText: 'Conflict' });

      expect(ids()).toEqual([RUN_A]);
      expect(conversation.errorKey()).toBe(ERROR_BUSY_KEY);
      expect(done).not.toHaveBeenCalled();
    });

    it('keeps a run that came while the close was on its way', () => {
      conversation.append(answeredRun(RUN_A, 1));

      conversation.close();
      conversation.append(answeredRun(RUN_C, 3));
      http.expectOne(CLOSE_URL).flush(null, { status: 204, statusText: 'No Content' });

      expect(ids()).toEqual([RUN_C]);
    });

    it('clears a conversation the server no longer knows', () => {
      conversation.append(answeredRun(RUN_A, 1));

      conversation.close();
      http.expectOne(CLOSE_URL).flush({}, gone);

      expect(ids()).toEqual([]);
    });
  });
});

describe('the conversation of a page inside the client shell', () => {
  it('announces per run whether it works or waits, also for a run that was over when first seen', () => {
    const channel = fakeConversationChannel();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), RunConversationService, hostedShellHost(), conversationChannelProvider(channel)],
    });
    const conversation = TestBed.inject(RunConversationService);

    conversation.append(answeredRun(RUN_A, 1));
    TestBed.tick();
    conversation.append(waitingRun(RUN_B, 2, CARD_B));
    TestBed.tick();

    expect(channel.announceActivity.mock.calls).toEqual([[{ runId: RUN_A, open: false }], [{ runId: RUN_B, open: true }]]);
  });

  it('says once that a card no longer waits, also while the run works on', () => {
    const channel = fakeConversationChannel();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), RunConversationService, hostedShellHost(), conversationChannelProvider(channel)],
    });
    const conversation = TestBed.inject(RunConversationService);

    conversation.append(waitingRun(RUN_B, 2, CARD_B));
    TestBed.tick();
    expect(channel.announceCardSettled).not.toHaveBeenCalled();
    conversation.runs.set([workingRun(RUN_B, 2)]);
    TestBed.tick();
    conversation.runs.set([answeredRun(RUN_B, 2)]);
    TestBed.tick();

    expect(channel.announceCardSettled).toHaveBeenCalledExactlyOnceWith();
  });
});
