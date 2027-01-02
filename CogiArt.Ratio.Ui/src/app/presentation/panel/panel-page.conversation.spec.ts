// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { fakeArgumentsLayout } from '../../testing/arguments-layout.testing';
import { conversationChannelProvider, fakeConversationChannel } from '../../testing/conversation-channel.testing';
import { FakeSessionState } from '../../testing/fake-session-state.testing';
import { mountRatioApp, RatioApp } from '../../testing/ratio-app.testing';
import { answeredRun, CARD_A, CLOSE_URL, CURRENT_URL, RUN_A, RUN_B, RUN_C, waitingRun, workingRun } from '../../testing/run-fixtures.testing';
import { fakeShellSignals, hostedShellHost, shellSignalsProvider } from '../../testing/shell-host.testing';
import { CARD_HOLD_MS } from '../../domain/constants/run.constants';
import { RunView } from '../../domain/models/runs/run-view.interface';

describe('the conversation of the chat panel across reload and close', () => {
  let channel: ReturnType<typeof fakeConversationChannel>;
  let app: RatioApp;

  let restoreLayout: () => void;

  beforeEach(() => {
    restoreLayout = fakeArgumentsLayout();
    channel = fakeConversationChannel();
  });

  afterEach(() => {
    restoreLayout();
    TestBed.inject(HttpTestingController).verify();
    vi.useRealTimers();
  });

  const http = () => TestBed.inject(HttpTestingController);
  const mount = async (url = '/panel', hosted = true): Promise<void> => {
    app = await mountRatioApp(new FakeSessionState('SignedIn'), url, [
      ...(hosted ? [hostedShellHost()] : []),
      shellSignalsProvider(fakeShellSignals()),
      conversationChannelProvider(channel),
    ]);
  };
  const refresh = (): void => {
    TestBed.tick();
    app.fixture.detectChanges();
  };
  const find = <T extends HTMLElement>(selector: string): T | null => app.element.querySelector<T>(selector);
  const text = () => app.element.textContent ?? '';
  const read = (id: string) => http().expectOne((request) => request.url === '/api/runs/' + id);
  const answer = (view: RunView): void => {
    read(view.id).flush(view);
    refresh();
  };
  const current = (...ids: string[]): void => {
    const request = http().expectOne(CURRENT_URL);
    if (ids.length === 0) request.flush(null, { status: 204, statusText: 'No Content' });
    else request.flush({ runIds: ids });
    refresh();
  };
  const accept = (runId: string, continuedRunId: string | null = null): void => {
    channel.accepted.next({ runId, continuedRunId });
    refresh();
  };
  const startOver = (): void => {
    find<HTMLButtonElement>('.kc-panel-new')!.click();
    refresh();
  };
  const closed = (status = 204): unknown => {
    const request = http().expectOne(CLOSE_URL);
    request.flush(status === 204 ? null : {}, { status, statusText: String(status) });
    refresh();
    return request.request.body;
  };
  const pressDialog = async (selector: string): Promise<void> => {
    (document.querySelector(`ngb-modal-window ${selector}`) as HTMLButtonElement).click();
    await new Promise((resolve) => setTimeout(resolve));
    refresh();
  };
  const becomeVisible = (): void => {
    document.dispatchEvent(new Event('visibilitychange'));
    refresh();
  };

  it('tells the bar which page its run names, once', async () => {
    await mount();
    current();
    accept(RUN_A);
    const pageWish = { role: 'conduct', page: 'memory', jump: true };

    answer({ ...answeredRun(RUN_A, 1), pageWish });

    expect(channel.announcePageWished).toHaveBeenCalledExactlyOnceWith({ runId: RUN_A, wish: pageWish });
  });

  it.each([true, false])('shows the current conversation after a reload (hosted %s)', async (hosted) => {
    await mount('/panel', hosted);
    current(RUN_A, RUN_B);
    answer(answeredRun(RUN_A, 1, 'first answer'));
    answer(waitingRun(RUN_B, 2));

    expect(text()).toContain('first answer');
    expect(find('.ratio-confirm-approve')).not.toBeNull();
  });

  it('shows the waiting run when the bar was refused because of its card, held for a moment', async () => {
    await mount();
    current(RUN_A);
    answer(answeredRun(RUN_A, 1));
    vi.useFakeTimers();

    channel.cardWaiting.next();
    refresh();
    current(RUN_B);
    answer(waitingRun(RUN_B, 2));

    expect(find<HTMLButtonElement>('.ratio-confirm-approve')!.disabled).toBe(true);
    vi.advanceTimersByTime(CARD_HOLD_MS);
    refresh();
    expect(find<HTMLButtonElement>('.ratio-confirm-approve')!.disabled).toBe(false);
    expect(find('.ratio-confirm-approve')!.getAttribute('aria-disabled')).toBeNull();
  });

  it('shows the waiting run although the run of the address was not answered for yet', async () => {
    await mount('/panel?order=' + RUN_A);
    answer(answeredRun(RUN_A, 1));
    current();

    channel.cardWaiting.next();
    refresh();
    current(RUN_B);
    answer(waitingRun(RUN_B, 2));

    expect(find('.ratio-confirm-approve')).not.toBeNull();
  });

  it('shows the earlier messages of the run of the address when the current conversation holds it', async () => {
    await mount('/panel?order=' + RUN_B);
    current(RUN_A, RUN_B);
    for (const request of http().match((pending) => pending.url === '/api/runs/' + RUN_B)) request.flush(answeredRun(RUN_B, 2, 'second answer'));
    answer(answeredRun(RUN_A, 1, 'first answer'));

    expect(text().indexOf('first answer')).toBeLessThan(text().indexOf('second answer'));
    expect(app.element.querySelectorAll('.ratio-message').length).toBe(2);
  });

  it('lets the run of the address win over another current conversation', async () => {
    await mount('/panel?order=' + RUN_B);
    current(RUN_A);
    answer(answeredRun(RUN_B, 2, 'ordered answer'));

    expect(text()).toContain('ordered answer');
  });

  it('keeps the run of the address when a later current conversation is another one, and shows its card too', async () => {
    await mount('/panel?order=' + RUN_B);
    current(RUN_A);
    answer(answeredRun(RUN_B, 2, 'ordered answer'));

    becomeVisible();
    current(RUN_A);
    answer(waitingRun(RUN_A, 1));

    expect(text()).toContain('ordered answer');
    expect(find('.ratio-confirm-approve')).not.toBeNull();
  });

  it('reads the current conversation again when it becomes visible', async () => {
    await mount();
    current();

    becomeVisible();
    current(RUN_A);
    answer(answeredRun(RUN_A, 1, 'meanwhile'));

    expect(text()).toContain('meanwhile');
  });

  const newButton = () => find<HTMLButtonElement>('.kc-panel-new')!;

  it('offers no new conversation while an accepted run is still being read, so its card is never cancelled unseen', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    await mount();
    current();
    accept(RUN_A);
    read(RUN_A).flush({}, { status: 500, statusText: 'Server Error' });
    refresh();
    expect(newButton().disabled).toBe(true);
    startOver();
    http().expectNone(CLOSE_URL);

    await vi.advanceTimersByTimeAsync(1000);
    answer(waitingRun(RUN_A, 1));

    expect(newButton().disabled).toBe(false);
    startOver();
    http().expectNone(CLOSE_URL);
    await pressDialog('.btn-danger');
    expect(closed()).toEqual({ runIds: [RUN_A] });
    expect(channel.announceCleared).toHaveBeenCalledTimes(1);
  });

  it('names no unread run for a click that lands before the button is drawn disabled', async () => {
    await mount();
    current();
    channel.accepted.next({ runId: RUN_A, continuedRunId: null });

    newButton().click();

    http().expectNone(CLOSE_URL);
    http().expectNone(CURRENT_URL);
    answer(waitingRun(RUN_A, 1));
  });

  it('leaves Escape to the open question and does not close the panel behind it', async () => {
    await mount();
    current(RUN_A);
    answer(waitingRun(RUN_A, 1));
    startOver();

    document.querySelector('ngb-modal-window')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));

    expect(channel.announceClosed).not.toHaveBeenCalled();
    await pressDialog('.cancel-btn');
  });

  it('offers no new conversation while the current one is being read', async () => {
    await mount();

    expect(newButton().disabled).toBe(true);
    current(RUN_A);
    expect(newButton().disabled).toBe(true);
    answer(waitingRun(RUN_A, 1));

    expect(newButton().disabled).toBe(false);
  });

  it('keeps everything when the server still works on the conversation', async () => {
    await mount();
    current();
    accept(RUN_A);
    answer(answeredRun(RUN_A, 1, 'first answer'));

    startOver();
    closed(409);

    expect(text()).toContain('first answer');
    expect(find('#ratio-panel-error')?.textContent).toContain('ratio.error.busy');
    expect(channel.announceCleared).not.toHaveBeenCalled();
  });

  it.each([null, RUN_C])('never drops a waiting card for a run that does not continue a known one (%s)', async (continued) => {
    await mount();
    current();
    accept(RUN_A);
    answer(waitingRun(RUN_A, 1, CARD_A));

    accept(RUN_B, continued);
    answer(answeredRun(RUN_B, 2, 'new subject'));

    expect(find('.ratio-confirm-approve')).not.toBeNull();
    expect(text()).toContain('new subject');
  });

  it('never drops a card that was still being read', async () => {
    await mount();
    current();
    accept(RUN_A);
    const reading = read(RUN_A);
    accept(RUN_B);
    reading.flush(waitingRun(RUN_A, 1));
    refresh();
    answer(answeredRun(RUN_B, 2));

    expect(find('.ratio-confirm-approve')).not.toBeNull();
  });

  it('does not name an accepted run whose read failed, and shows it later', async () => {
    await mount();
    current();
    accept(RUN_A);
    answer(answeredRun(RUN_A, 1, 'first answer'));
    accept(RUN_B, RUN_A);
    read(RUN_B).flush({}, { status: 403, statusText: 'Forbidden' });
    refresh();

    startOver();

    expect(closed()).toEqual({ runIds: [RUN_A] });
    window.dispatchEvent(new Event('focus'));
    refresh();
    for (const request of http().match((pending) => pending.url === '/api/runs/' + RUN_B)) request.flush(waitingRun(RUN_B, 2, CARD_A));
    refresh();
    expect(find<HTMLButtonElement>('.ratio-confirm-approve')!.disabled).toBe(true);
  });

  it.each(['before', 'after'])('takes the current conversation when the run of the address is gone (404 %s the current answer)', async (order) => {
    await mount('/panel?order=' + RUN_B);
    const gone = () => {
      for (const request of http().match((pending) => pending.url === '/api/runs/' + RUN_B)) {
        if (!request.cancelled) request.flush({}, { status: 404, statusText: 'Not Found' });
      }
      refresh();
    };
    if (order === 'before') {
      gone();
      current(RUN_A);
    } else {
      current(RUN_A);
      gone();
    }
    current(RUN_A);
    answer(answeredRun(RUN_A, 1, 'current answer'));

    expect(text()).toContain('current answer');
  });

  it('shows the current conversation instead of reporting success when nothing is shown', async () => {
    await mount();
    current();

    startOver();
    current(RUN_A);
    answer(answeredRun(RUN_A, 1, 'unseen answer'));

    expect(text()).toContain('unseen answer');
    expect(channel.announceCleared).not.toHaveBeenCalled();
  });

  it.each([true, false])('retries the first read of an accepted run (hosted %s)', async (hosted) => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    await mount('/panel', hosted);
    current();
    accept(RUN_A);
    read(RUN_A).flush({}, { status: 500, statusText: 'Server Error' });
    await vi.advanceTimersByTimeAsync(1000);
    answer(waitingRun(RUN_A, 1));

    expect(find('.ratio-confirm-approve')).not.toBeNull();
  });

  it('takes a broken poll up again on focus in a plain browser', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    await mount('/panel', false);
    current();
    accept(RUN_A);
    answer(workingRun(RUN_A, 1));
    for (let attempt = 0; attempt <= 3; attempt++) {
      await vi.advanceTimersByTimeAsync(2000);
      read(RUN_A).flush({}, { status: 500, statusText: 'Server Error' });
    }

    window.dispatchEvent(new Event('focus'));
    refresh();

    read(RUN_A).flush({ ...waitingRun(RUN_A, 1), messages: [] });
  });

  it('empties itself at once when another window signed out, also against a read still on its way', async () => {
    await mount();
    current(RUN_A, RUN_B);
    answer(answeredRun(RUN_A, 1, 'private answer'));
    answer(waitingRun(RUN_B, 2));
    accept(RUN_C);
    const late = read(RUN_C);
    app.session.onLoad = 'SignedOut';

    channel.signedOut.next();
    refresh();

    expect(text()).not.toContain('private answer');
    expect(find('.ratio-confirm-approve')).toBeNull();
    expect(late.cancelled).toBe(true);
    expect(app.session.loads).toBeGreaterThan(0);
  });
});
