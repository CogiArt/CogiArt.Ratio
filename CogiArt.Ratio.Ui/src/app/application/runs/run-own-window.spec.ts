// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { APPROVE, CARD_HOLD_MS, ConfirmationDecision, DECLINE } from '../../domain/constants/run.constants';
import { answeredRun, CARD_A, RUN_A, waitingRun } from '../../testing/run-fixtures.testing';
import { RunConversationService } from './run-conversation.service';

describe('a decision while Ratio is shown inside another page', () => {
  let conversation: RunConversationService;
  let http: HttpTestingController;
  let closeWindow: () => void;
  const confirm = vi.fn();
  const path = '/api/runs/' + RUN_A;

  beforeEach(() => {
    vi.useFakeTimers();
    confirm.mockReset().mockReturnValue(new Promise<void>((resolve) => (closeWindow = resolve)));
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        RunConversationService,
        { provide: KC_FRAME_OUTSIDE, useValue: { confirm } },
      ],
    });
    conversation = TestBed.inject(RunConversationService);
    http = TestBed.inject(HttpTestingController);
    conversation.append(waitingRun(RUN_A, 1, CARD_A));
    vi.advanceTimersByTime(CARD_HOLD_MS);
  });

  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  const decide = (decision: ConfirmationDecision): void => {
    const run = conversation.runs()[0];
    conversation.decide(run, run.pending[0], decision);
  };

  it('allows in the own window and reads the run again when that is gone', async () => {
    decide(APPROVE);

    const plain = (id: string): string => id.replaceAll('-', '');
    expect(confirm).toHaveBeenCalledWith({ at: 'Ratio', kind: 'confirm', ref: `run-${plain(RUN_A)}-${plain(CARD_A)}` });
    expect(conversation.canDecide(conversation.runs()[0])).toBe(false);
    expect(conversation.activityKey()).toBeNull();
    http.expectNone((request) => request.url.startsWith(path));

    closeWindow();
    await vi.advanceTimersByTimeAsync(0);
    http.expectOne((request) => request.method === 'GET' && request.url === path).flush(answeredRun(RUN_A, 1));

    expect(conversation.runs()[0].pending).toEqual([]);
    expect(conversation.decisions()).toEqual({});
  });

  it('sends a yes the server takes from here without the own window, and falls back to it on a refusal', () => {
    const run = conversation.runs()[0];
    conversation.decide(run, { ...run.pending[0], allowedInFrame: true }, APPROVE);

    expect(confirm).not.toHaveBeenCalled();
    const sent = http.expectOne({ method: 'POST', url: `${path}/confirmations/${CARD_A}` });
    expect(sent.request.body).toEqual({ decision: APPROVE });
    sent.flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Fresh-Sign-In': 'own-page' } });
    expect(confirm).toHaveBeenCalledTimes(1);
  });

  it.each([
    ['of a recovery session', 403],
    ['of a question that no longer waits', 404],
  ])('opens no window on the refusal %s', (_, status) => {
    const run = conversation.runs()[0];
    conversation.decide(run, { ...run.pending[0], allowedInFrame: true }, APPROVE);

    http.expectOne({ method: 'POST', url: `${path}/confirmations/${CARD_A}` }).flush(null, { status, statusText: 'Refused' });
    http.match((request) => request.method === 'GET' && request.url === path);

    expect(confirm).not.toHaveBeenCalled();
  });

  it('leaves the card as it is when the window was closed without a yes', async () => {
    decide(APPROVE);
    closeWindow();
    await vi.advanceTimersByTimeAsync(0);
    http.expectOne((request) => request.method === 'GET' && request.url === path).flush(waitingRun(RUN_A, 1, CARD_A));
    await vi.advanceTimersByTimeAsync(CARD_HOLD_MS);

    expect(conversation.runs()[0].pending.map((pending) => pending.id)).toEqual([CARD_A]);
    expect(conversation.canDecide(conversation.runs()[0])).toBe(true);
  });

  it('keeps asking to decide first while the own window is open, and not once the yes is being carried out', async () => {
    decide(APPROVE);

    expect(conversation.waiting()).toBe(true);

    closeWindow();
    await vi.advanceTimersByTimeAsync(0);
    http.expectOne((request) => request.method === 'GET' && request.url === path).flush({ ...waitingRun(RUN_A, 1, CARD_A), status: 'Working' });

    expect(conversation.waiting()).toBe(false);
  });

  it('no longer asks to decide first while the decision made here is on its way', () => {
    expect(conversation.waiting()).toBe(true);

    decide(DECLINE);

    expect(conversation.waiting()).toBe(false);
    http.expectOne({ method: 'POST', url: `${path}/confirmations/${CARD_A}` }).flush(answeredRun(RUN_A, 1));
  });

  it('declines right here', () => {
    decide(DECLINE);

    expect(confirm).not.toHaveBeenCalled();
    const sent = http.expectOne({ method: 'POST', url: `${path}/confirmations/${CARD_A}` });
    expect(sent.request.body).toEqual({ decision: DECLINE });
    sent.flush(answeredRun(RUN_A, 1));
  });
});
