// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { APPROVE, ERROR_BUSY_KEY, ERROR_FAILED_KEY, STOPPED } from '../../domain/constants/run.constants';
import { answeredRun, CARD_A, CARD_B, CLOSE_URL, CURRENT_URL, RUN_A, RUN_B, RUN_C, waitingRun, workingRun } from '../../testing/run-fixtures.testing';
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

  describe('cancel', () => {
    it('cancels the run whose decision is on its way, not an older waiting one', () => {
      conversation.runs.set([waitingRun(RUN_A, 1, CARD_A), waitingRun(RUN_B, 2, CARD_B)]);
      const run = conversation.runs()[1];
      conversation.decide(run, run.pending[0], APPROVE);

      conversation.cancel();

      http.expectOne('/api/runs/' + RUN_B + '/cancel').flush(answeredRun(RUN_B, 2));
      http.expectOne('/api/runs/' + RUN_B + '/confirmations/' + CARD_B).flush(answeredRun(RUN_B, 2));
    });

    it('takes the newest waiting card when several wait and none is being decided', () => {
      conversation.runs.set([waitingRun(RUN_A, 1, CARD_A), waitingRun(RUN_B, 2, CARD_B)]);

      conversation.cancel();

      http.expectOne('/api/runs/' + RUN_B + '/cancel').flush(answeredRun(RUN_B, 2));
      expect(conversation.runs()[0].pending.length).toBe(1);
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
      current().flush(null, { status: 204, statusText: 'No Content' });

      expect(conversation.waiting()).toBe(false);
      expect(conversation.runs()[0].messages.length).toBe(1);
    });

    it('drops an answer that arrives after the owner started over', () => {
      conversation.append(answeredRun(RUN_A, 1));
      conversation.restore();
      conversation.close();
      current().flush({ runIds: [RUN_A] });
      http.expectOne(CLOSE_URL).flush(null, { status: 204, statusText: 'No Content' });
      current().flush(null, { status: 204, statusText: 'No Content' });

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

  describe('after the last open run', () => {
    const restoreNothing = (): void => {
      conversation.restore();
      current().flush(null, { status: 204, statusText: 'No Content' });
    };

    it('brings the next waiting card once the shown one is decided, keeping the answer', () => {
      restoreNothing();
      conversation.append(waitingRun(RUN_B, 2, CARD_B));
      const run = conversation.runs()[0];

      conversation.decide(run, run.pending[0], APPROVE);
      http.expectOne('/api/runs/' + RUN_B + '/confirmations/' + CARD_B).flush(answeredRun(RUN_B, 2));
      current().flush({ runIds: [RUN_A] });
      read(RUN_A).flush(waitingRun(RUN_A, 1));

      expect(ids()).toEqual([RUN_A, RUN_B]);
    });

    it('brings it after a new conversation too', () => {
      restoreNothing();
      conversation.append(answeredRun(RUN_B, 2));

      conversation.close();
      http.expectOne(CLOSE_URL).flush(null, { status: 204, statusText: 'No Content' });
      current().flush({ runIds: [RUN_A] });
      read(RUN_A).flush(waitingRun(RUN_A, 1));

      expect(ids()).toEqual([RUN_A]);
    });

    it('adds no finished conversation that way', () => {
      restoreNothing();
      conversation.append(waitingRun(RUN_B, 2, CARD_B));

      conversation.cancel();
      http.expectOne('/api/runs/' + RUN_B + '/cancel').flush(answeredRun(RUN_B, 2));
      current().flush({ runIds: [RUN_A] });
      read(RUN_A).flush(answeredRun(RUN_A, 1));

      expect(ids()).toEqual([RUN_B]);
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
