// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController, TestRequest } from '@angular/common/http/testing';
import { CARD_HOLD_MS } from '../../domain/constants/run.constants';
import { TestBed } from '@angular/core/testing';
import { EMPTY_RUN_MEMORY } from '../../domain/constants/memory.constants';
import { RunView } from '../../domain/models/runs/run-view.interface';
import { fakeArgumentsLayout } from '../../testing/arguments-layout.testing';
import { conversationChannelProvider, fakeConversationChannel } from '../../testing/conversation-channel.testing';
import { FakeSessionState } from '../../testing/fake-session-state.testing';
import { mountRatioApp, RatioApp } from '../../testing/ratio-app.testing';
import { fakeShellSignals, hostedShellHost, shellSignalsProvider } from '../../testing/shell-host.testing';

const FIRST = '11111111-1111-1111-1111-111111111111';
const SECOND = '22222222-2222-2222-2222-222222222222';
const PENDING = '33333333-3333-3333-3333-333333333333';

const answered = (id: string, text: string): RunView => ({
  id,
  status: 'Answered',
  stopReason: 'None',
  messages: [{ role: 'Assistant', text, segments: [] }],
  messageCount: 1,
  pending: [],
  notices: [{ kind: 'NotConnected', app: 'Auditus' }],
  callNotices: [],
  memory: EMPTY_RUN_MEMORY,
});

const waiting = (id: string): RunView => ({
  ...answered(id, 'I prepared it'),
  status: 'AwaitingConfirmation',
  pending: [{ id: PENDING, connectionName: 'Dictor', toolName: 'create_draft', title: null, arguments: '{}', expiresUtc: '2026-12-22T12:00:00Z', earlierCallMayHaveRun: false }],
});

describe('the chat panel', () => {
  let signals: ReturnType<typeof fakeShellSignals>;
  let channel: ReturnType<typeof fakeConversationChannel>;
  let app: RatioApp;
  let session: FakeSessionState;

  let restoreLayout: () => void;

  beforeEach(() => {
    restoreLayout = fakeArgumentsLayout();
    signals = fakeShellSignals();
    channel = fakeConversationChannel();
    session = new FakeSessionState('SignedIn');
  });

  afterEach(() => {
    restoreLayout();
    TestBed.inject(HttpTestingController).match('/api/runs/current');
    TestBed.inject(HttpTestingController).verify();
    vi.useRealTimers();
  });

  const mount = async (url = '/panel', hosted = true): Promise<void> => {
    app = await mountRatioApp(session, url, [...(hosted ? [hostedShellHost()] : []), shellSignalsProvider(signals), conversationChannelProvider(channel)]);
    for (const request of http().match('/api/runs/current')) request.flush(null, { status: 204, statusText: 'No Content' });
  };
  const http = () => TestBed.inject(HttpTestingController);
  const refresh = (): void => {
    TestBed.tick();
    app.fixture.detectChanges();
  };
  const find = <T extends HTMLElement>(selector: string): T | null => app.element.querySelector<T>(selector);
  const text = () => app.element.textContent ?? '';
  const click = (selector: string): void => {
    (find<HTMLButtonElement>(selector) as HTMLButtonElement).click();
    refresh();
  };
  const readRequest = (id: string): TestRequest => http().expectOne((request) => request.url === '/api/runs/' + id);
  const read = (view: RunView): void => {
    readRequest(view.id).flush(view);
    refresh();
  };
  const closeConversation = (): void => {
    http().expectOne('/api/runs/current/close').flush(null, { status: 204, statusText: 'No Content' });
    refresh();
  };
  const accept = (runId: string, continuedRunId: string | null = null): void => {
    channel.accepted.next({ runId, continuedRunId });
    refresh();
  };

  it('is a page of its own without header, navigation, footer or composer', async () => {
    await mount();

    expect(find('#ratio-panel-page')).not.toBeNull();
    for (const absent of ['kc-app-frame', 'ratio-request-composer', 'textarea']) {
      expect(find(absent), absent).toBeNull();
    }
    expect(document.documentElement.classList.contains('ratio-panel-page')).toBe(true);
  });

  it('reads the run of the query parameter order', async () => {
    await mount('/panel?order=' + FIRST);

    read(answered(FIRST, 'Here it is'));

    expect(text()).toContain('Here it is');
  });

  it.each(['abc', '../memory', FIRST + 'x'])('ignores an order that is no id: %s', async (order) => {
    await mount('/panel?order=' + encodeURIComponent(order));

    http().expectNone(() => true);
  });

  it('shows an empty panel with a hint for a run the server no longer knows, without trying again', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    await mount('/panel?order=' + FIRST);

    readRequest(FIRST).flush({}, { status: 404, statusText: 'Not Found' });
    refresh();
    window.dispatchEvent(new Event('focus'));
    await vi.advanceTimersByTimeAsync(5000);

    expect(find('#ratio-chat-empty')?.textContent).toContain('ratio.panel.expired');
  });

  it('reads a run once when the address and the bar both name it', async () => {
    await mount('/panel?order=' + FIRST);
    accept(FIRST);

    read(answered(FIRST, 'once'));
  });

  it('appends a follow-up run and replaces the conversation for a fresh one', async () => {
    await mount();
    accept(FIRST);
    read(answered(FIRST, 'first answer'));
    accept(SECOND, FIRST);
    read(answered(SECOND, 'second answer'));
    expect(text()).toContain('first answer');
    expect(text()).toContain('second answer');

    accept(PENDING);
    read(answered(PENDING, 'fresh answer'));

    expect(text()).not.toContain('first answer');
    expect(text()).toContain('fresh answer');
  });

  it('polls a working run like the main page and offers to cancel it', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    await mount();
    accept(FIRST);
    read({ ...answered(FIRST, 'thinking'), status: 'Working' });
    expect(find('#ratio-panel-activity')?.textContent).toContain('ratio.chat.working');

    click('#ratio-panel-cancel');
    http().expectOne('/api/runs/' + FIRST + '/cancel').flush({ ...answered(FIRST, 'thinking'), status: 'Stopped', stopReason: 'Cancelled' });
    refresh();
    await vi.advanceTimersByTimeAsync(1000);
    read({ ...answered(FIRST, 'thinking'), status: 'Stopped', stopReason: 'Cancelled', messages: [] });

    expect(find('#ratio-panel-cancel')).toBeNull();
    expect(text()).toContain('ratio.stop.cancelled');
  });

  it('confirms a waiting call only by a click on its card: nothing is focused and no key decides', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    await mount();
    accept(FIRST);
    read(waiting(FIRST));

    expect(find('[autofocus]')).toBeNull();
    expect(document.activeElement?.classList.contains('ratio-confirm-approve')).toBe(false);
    for (const key of ['Enter', ' ', 'Escape']) {
      document.body.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }));
    }
    channel.cleared.next();
    channel.closed.next();
    http().expectNone(() => true);

    click('.ratio-confirm-approve');
    http().expectNone(() => true);
    await vi.advanceTimersByTimeAsync(CARD_HOLD_MS);
    refresh();
    click('.ratio-confirm-approve');

    const request = http().expectOne('/api/runs/' + FIRST + '/confirmations/' + PENDING);
    expect(request.request.body).toEqual({ decision: 'Approve' });
    request.flush(answered(FIRST, 'I prepared it'));
  });

  it('starts a new conversation and tells the bar', async () => {
    await mount();
    accept(FIRST);
    read(answered(FIRST, 'first answer'));

    click('#ratio-chat-new');
    closeConversation();

    expect(text()).not.toContain('first answer');
    expect(channel.announceCleared).toHaveBeenCalledTimes(1);
  });

  it('starts no new conversation while a read is on its way, only once the run is shown', async () => {
    await mount();
    accept(FIRST);
    const request = readRequest(FIRST);
    click('#ratio-chat-new');
    http().expectNone('/api/runs/current/close');

    request.flush(answered(FIRST, 'late answer'));
    refresh();
    click('#ratio-chat-new');
    closeConversation();

    expect(text()).not.toContain('late answer');
  });

  it.each(['click', 'escape'])('closes by %s: tells the bar and the shell, drops the focus', async (way) => {
    await mount();

    if (way === 'click') {
      find('#ratio-panel-close')!.focus();
      click('#ratio-panel-close');
    } else {
      document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    }

    expect(signals.closePanel).toHaveBeenCalledTimes(1);
    expect(channel.announceClosed).toHaveBeenCalledTimes(1);
    expect(document.activeElement).toBe(document.body);
  });

  it('shows the notices without a way to the settings and has no link at all', async () => {
    await mount();
    accept(FIRST);
    read(answered(FIRST, 'x'));

    expect(text()).toContain('ratio.notice.not-connected');
    expect(find('.ratio-notice-link')).toBeNull();
    expect(app.element.querySelector('a')).toBeNull();
    expect(app.router.url).toBe('/panel');
  });

  it.each(['SignedOut', 'SetupRequired'] as const)('stays on /panel while %s, says so and offers no sign-in of its own', async (state) => {
    session.set(state);
    await mount();

    expect(app.router.url).toBe('/panel');
    expect(find('#ratio-panel-access')).not.toBeNull();
    expect(find('#ratio-panel-access button')).toBeNull();
    session.set('SignedIn');
    refresh();
    expect(find('#ratio-panel-access')).toBeNull();
  });

  it('hides the conversation when the session ends and reads what it missed after the next sign-in', async () => {
    await mount();
    session.set('SignedOut');
    refresh();
    accept(FIRST);
    readRequest(FIRST).flush({}, { status: 401, statusText: 'Unauthorized' });
    refresh();
    await app.fixture.whenStable();
    expect(app.router.url).toBe('/panel');
    expect((find('#ratio-panel-conversation') as HTMLElement).hasAttribute('hidden')).toBe(true);

    session.set('SignedIn');
    refresh();
    read(answered(FIRST, 'after sign-in'));

    expect(text()).toContain('after sign-in');
  });

  it('asks the session at the start, on focus and for every accepted run', async () => {
    await mount();
    expect(session.loads).toBe(1);

    window.dispatchEvent(new Event('focus'));
    accept(FIRST);
    read(answered(FIRST, 'x'));

    expect(session.loads).toBe(3);
  });

  describe('in a plain browser', () => {
    it('needs a signed-in owner', async () => {
      session.set('SignedOut');
      await mount('/panel', false);

      expect(app.router.url).toBe('/login?returnUrl=%2Fpanel');
    });

    it('offers the settings from a notice and has no close control', async () => {
      await mount('/panel', false);
      accept(FIRST);
      read(answered(FIRST, 'x'));

      expect(find('#ratio-panel-close')).toBeNull();
      expect(find('.ratio-notice-link')).not.toBeNull();
      document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      expect(signals.closePanel).not.toHaveBeenCalled();
    });
  });
});
