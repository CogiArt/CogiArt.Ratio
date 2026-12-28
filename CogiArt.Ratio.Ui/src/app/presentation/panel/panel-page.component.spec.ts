// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { By } from '@angular/platform-browser';
import { KC_FRAME_OUTSIDE, KcFrameAction, KcFramePanelState } from '@cogiart/common/frame/outside';
import { TranslateService } from '@ngx-translate/core';
import { readFileSync } from 'fs';
import { join } from 'path';
import { PanelPageComponent } from './panel-page.component';
import { HttpTestingController, TestRequest } from '@angular/common/http/testing';
import { CARD_HOLD_MS, READINESS_RECHECK_MS } from '../../domain/constants/run.constants';
import { TestBed } from '@angular/core/testing';
import { KcShellBridgeService, KcShellMessage } from '@cogiart/common/core';
import { EMPTY_RUN_MEMORY } from '../../domain/constants/memory.constants';
import { RunView } from '../../domain/models/runs/run-view.interface';
import { fakeArgumentsLayout } from '../../testing/arguments-layout.testing';
import { conversationChannelProvider, fakeConversationChannel } from '../../testing/conversation-channel.testing';
import { FakeSessionState } from '../../testing/fake-session-state.testing';
import { fakeShellBridge } from '../../testing/fake-shell-bridge.testing';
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
    TestBed.inject(HttpTestingController).match('/api/readiness');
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

  it('reads the hints anew for a settled run and drops one that is no longer true', async () => {
    await mount('/panel?order=' + FIRST);
    read(answered(FIRST, 'Here it is'));
    expect(text()).toContain('ratio.notice.not-connected');

    for (const request of http().match('/api/readiness')) request.flush({ notices: [] });
    refresh();

    expect(text()).not.toContain('ratio.notice.not-connected');
  });

  it('drops the hint by itself once the app was connected elsewhere, also after a read that failed, and then asks no more', async () => {
    await mount('/panel?order=' + FIRST);
    vi.useFakeTimers();
    read(answered(FIRST, 'Here it is'));
    for (const request of http().match('/api/readiness')) request.flush({ notices: [{ kind: 'NotConnected', app: 'Auditus' }] });
    refresh();

    vi.advanceTimersByTime(READINESS_RECHECK_MS);
    http().expectOne('/api/readiness').flush(null, { status: 502, statusText: 'Bad Gateway' });
    refresh();
    expect(text()).toContain('ratio.notice.not-connected');

    vi.advanceTimersByTime(READINESS_RECHECK_MS);
    http().expectOne('/api/readiness').flush({ notices: [] });
    refresh();
    expect(text()).not.toContain('ratio.notice.not-connected');

    vi.advanceTimersByTime(3 * READINESS_RECHECK_MS);
    http().expectNone('/api/readiness');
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

    click('.kc-panel-action[data-key="cancel"]');
    http().expectOne('/api/runs/' + FIRST + '/cancel').flush({ ...answered(FIRST, 'thinking'), status: 'Stopped', stopReason: 'Cancelled' });
    refresh();
    await vi.advanceTimersByTimeAsync(1000);
    read({ ...answered(FIRST, 'thinking'), status: 'Stopped', stopReason: 'Cancelled', messages: [] });

    expect(find('.kc-panel-action[data-key="cancel"]')).toBeNull();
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

    click('.kc-panel-new');
    closeConversation();

    expect(text()).not.toContain('first answer');
    expect(channel.announceCleared).toHaveBeenCalledTimes(1);
  });

  it('starts no new conversation while a read is on its way, only once the run is shown', async () => {
    await mount();
    accept(FIRST);
    const request = readRequest(FIRST);
    click('.kc-panel-new');
    http().expectNone('/api/runs/current/close');

    request.flush(answered(FIRST, 'late answer'));
    refresh();
    click('.kc-panel-new');
    closeConversation();

    expect(text()).not.toContain('late answer');
  });

  it('has the shared head, and Escape inside the frame closes once', async () => {
    await mount();

    expect(find('kc-panel-frame .kc-panel-role-name')?.textContent).toBe('ratio.app.name');
    find('.kc-panel-close')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    refresh();

    expect(signals.closePanel).toHaveBeenCalledTimes(1);
    expect(channel.announceClosed).toHaveBeenCalledTimes(1);
  });

  it.each(['click', 'escape'])('closes by %s: tells the bar and the shell, drops the focus', async (way) => {
    await mount();

    if (way === 'click') {
      find('.kc-panel-close')!.focus();
      click('.kc-panel-close');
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

  describe('a finished draft inside the client shell', () => {
    const ORDER = '6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b';
    const OPEN_PATH = `/__shell/open?role=write&page=item&item=${ORDER}`;
    const noted = (view: RunView): RunView => ({ ...view, drafts: [{ kind: 'Ready', url: `http://127.0.0.1:5090/orders/${ORDER}` }] });

    let signalled: string[];
    let bridge: ReturnType<typeof fakeShellBridge>;

    beforeEach(() => window.history.replaceState({}, '', '/panel'));
    afterEach(() => window.history.replaceState({}, '', '/'));

    const mountWith = async (fromPanel: boolean): Promise<void> => {
      signalled = [];
      bridge = fakeShellBridge();
      const shellBridge = {
        ...bridge,
        opensItems: () => !fromPanel,
        opensItemsFromPanel: () => fromPanel,
        sharesAppearance: () => true,
        signal: (path: string) => void signalled.push(path),
        afterListen: (run: () => void) => run(),
        lastOpenPath: () => signalled.at(-1) ?? null,
      };
      app = await mountRatioApp(session, '/panel', [
        hostedShellHost(),
        shellSignalsProvider(signals),
        conversationChannelProvider(channel),
        { provide: KcShellBridgeService, useValue: shellBridge },
      ]);
      for (const request of http().match('/api/runs/current')) request.flush(null, { status: 204, statusText: 'No Content' });
      accept(FIRST);
    };
    const fail = (): void => {
      bridge.post({ type: 'open-result', role: 'write', status: 'failed', reason: 'unavailable' } as KcShellMessage);
      refresh();
    };

    it('offers the button where the shell can show entries from the panel and asks for the order, without an appearance', async () => {
      await mountWith(true);
      read(noted(answered(FIRST, 'written')));

      expect(find('.ratio-draft-note')).toBeNull();
      click('.ratio-draft-jump');

      expect(signalled).toEqual([OPEN_PATH]);
      expect(find('#ratio-panel-shell-notice')).toBeNull();
    });

    it('says only where to look when the shell shows entries only from the main window', async () => {
      await mountWith(false);
      read(noted(answered(FIRST, 'written')));

      expect(find('.ratio-draft-jump')).toBeNull();
      expect(find('.ratio-draft-note')?.textContent).toContain('ratio.draft.look-in-dictor');
      expect(signalled).toEqual([]);
    });

    it('shows that the jump failed, lets it be dismissed and holds a waiting card both times', async () => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      await mountWith(true);
      const card = waiting(FIRST);
      const expiresUtc = new Date(Date.now() + 600_000).toISOString();
      read(noted({ ...card, pending: [{ ...card.pending[0], expiresUtc }] }));
      const approve = (): HTMLButtonElement => find<HTMLButtonElement>('.ratio-confirm-approve')!;
      const release = async (): Promise<void> => {
        await vi.advanceTimersByTimeAsync(CARD_HOLD_MS);
        refresh();
      };
      await release();
      click('.ratio-draft-jump');
      await release();
      expect(approve().disabled).toBe(false);

      fail();
      expect(find('#ratio-panel-shell-notice')?.textContent).toContain('frame.item-jump-failed');
      expect(find('#ratio-panel-shell-notice')?.getAttribute('role')).toBe('alert');
      expect(approve().disabled).toBe(true);

      await release();
      click('#ratio-panel-shell-notice-dismiss');
      expect(find('#ratio-panel-shell-notice')).toBeNull();
      expect(approve().disabled).toBe(true);
    });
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

      expect(find('.kc-panel-close')).toBeNull();
      expect(find('.ratio-notice-link')).not.toBeNull();
      document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      expect(signals.closePanel).not.toHaveBeenCalled();
    });
  });

  it('takes the whole window on its own and tells a frame that it can draw card and head', async () => {
    await mount();

    expect(find('kc-panel-frame')!.classList).toContain('kc-panel-fill');
    expect(readFileSync(join(process.cwd(), 'src', 'main.ts'), 'utf8')).toContain('kcStartApp(AppComponent, appConfig, { panelOutside: true })');
  });

  describe('in a chat window that draws card and head', () => {
    const chat = { close: vi.fn(), open: vi.fn(), panel: vi.fn<(state: KcFramePanelState | null) => void>() };
    const handlers = new Set<(action: KcFrameAction) => void>();
    const onAction = (handler: (action: KcFrameAction) => void) => (handlers.add(handler), () => handlers.delete(handler));
    beforeEach(async () => {
      chat.close.mockClear();
      chat.open.mockClear();
      chat.panel.mockClear();
      handlers.clear();
      TestBed.overrideProvider(KC_FRAME_OUTSIDE, { useValue: { chat, report: () => undefined, onAction, othersUnsaved: () => false } });
      await mount('/panel', false);
      refresh();
    });

    const state = () => chat.panel.mock.calls.at(-1)![0]!;
    const act = (action: KcFrameAction): void => {
      handlers.forEach((handler) => handler(action));
      refresh();
    };
    const command = (key: string): void => act({ type: 'panel', command: 'action', key });

    it('draws neither card nor head and reports what the head shows', () => {
      expect(find('.kc-panel-head')).toBeNull();
      expect(find('kc-panel-frame')!.className).not.toContain('kc-panel-fill');
      expect(state()).toEqual({ showNew: true, newDisabled: false, newLabel: undefined, actions: [] });
    });

    it('closes once for the cross of the head and for Escape inside and outside the panel', () => {
      act({ type: 'panel', command: 'close' });
      expect(chat.close).toHaveBeenCalledTimes(1);

      find('#ratio-panel-conversation')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      expect(chat.close).toHaveBeenCalledTimes(2);

      document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      expect(chat.close).toHaveBeenCalledTimes(3);
    });

    it('starts a new conversation when the head asks for it', () => {
      accept(FIRST);
      read(answered(FIRST, 'first answer'));

      act({ type: 'panel', command: 'new' });
      closeConversation();

      expect(text()).not.toContain('first answer');
      expect(channel.announceCleared).toHaveBeenCalledTimes(1);
    });

    it('offers cancel as a command of the head only while a run works, written in the language shown', async () => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      command('cancel');
      http().expectNone(() => true);
      accept(FIRST);
      read({ ...answered(FIRST, 'thinking'), status: 'Working' });
      expect(state().actions).toEqual([{ key: 'cancel', label: 'ratio.panel.cancel', icon: 'cancel', disabled: false }]);

      const translate = TestBed.inject(TranslateService);
      translate.setTranslation('de', { 'ratio.panel.cancel': 'Abbrechen' });
      translate.use('de');
      refresh();
      expect(state().actions[0].label).toBe('Abbrechen');

      command('cancel');
      expect(state().actions[0].disabled).toBe(true);
      command('cancel');
      http().expectOne('/api/runs/' + FIRST + '/cancel').flush({ ...answered(FIRST, 'thinking'), status: 'Stopped', stopReason: 'Cancelled' });
      refresh();
      await vi.advanceTimersByTimeAsync(1000);
      read({ ...answered(FIRST, 'thinking'), status: 'Stopped', stopReason: 'Cancelled', messages: [] });

      expect(state().actions).toEqual([]);
    });

    it('leaves a waiting card where it is while the head changes', () => {
      accept(FIRST);
      read(waiting(FIRST));
      const card = find('.ratio-confirm-approve');
      const scroll = find('.kc-panel-scroll');
      expect(state().actions.map((action) => action.key)).toEqual(['cancel']);

      const translate = TestBed.inject(TranslateService);
      translate.setTranslation('de', { 'ratio.panel.cancel': 'Abbrechen' });
      translate.use('de');
      refresh();

      expect(find('.ratio-confirm-approve')).toBe(card);
      expect(find('.kc-panel-scroll')).toBe(scroll);
    });

    it('offers only the way back while one conversation is looked at', async () => {
      const past = '00000000-0000-4000-8000-0000000000aa';
      await app.router.navigateByUrl(`/panel?look=${past}`);
      refresh();
      for (const request of http().match('/api/conversations')) {
        request.flush({ conversations: [{ id: past, runIds: [FIRST], current: false, status: 'Answered', title: 'x' }], keptMinutes: 30 });
      }
      refresh();
      read(answered(FIRST, 'an earlier answer'));

      expect(state()).toEqual({ showNew: false, newDisabled: false, newLabel: undefined, actions: [{ key: 'back', label: 'ratio.panel.back-to-current', icon: 'back' }] });
      expect(find('.ratio-panel-past button.btn')).toBeNull();
      command('back');
      await app.fixture.whenStable();
      refresh();

      expect(app.router.url).toBe('/panel');
      expect(state().actions).toEqual([]);
      expect(state().showNew).toBe(true);
    });
  });

  describe('in the chat window of a frame', () => {
    const chat = { close: vi.fn(), open: vi.fn() };
    beforeEach(async () => {
      chat.close.mockClear();
      chat.open.mockClear();
      TestBed.overrideProvider(KC_FRAME_OUTSIDE, { useValue: { chat, report: () => undefined, onAction: () => () => undefined, othersUnsaved: () => false } });
      await mount('/panel', false);
      refresh();
    });

    it('offers to close the window and closes it, also with Escape', () => {
      click('.kc-panel-close');
      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));

      expect(chat.close).toHaveBeenCalledTimes(2);
      expect(signals.closePanel).not.toHaveBeenCalled();
    });

    it('offers the settings links inside the client too', async () => {
      expect(app.fixture.debugElement.query(By.directive(PanelPageComponent)).componentInstance.linkable()).toBe(true);
    });

    describe('asked to look at one conversation', () => {
      const PAST = '00000000-0000-4000-8000-0000000000aa';
      const look = async (current = false) => {
        await app.router.navigateByUrl(`/panel?look=${PAST}`);
        refresh();
        for (const request of http().match('/api/conversations')) request.flush({ conversations: [{ id: PAST, runIds: [FIRST], current, status: 'Answered', title: 'x' }], keptMinutes: 30 });
        refresh();
      };

      it('shows it only to read, with no way to empty the current one, and goes back to that', async () => {
        await look();
        read(answered(FIRST, 'an earlier answer'));

        expect(find('ratio-past-conversation')!.textContent).toContain('an earlier answer');
        expect(find<HTMLElement>('#ratio-panel-conversation')!.hidden).toBe(true);
        expect(find('.kc-panel-new')).toBeNull();
        expect(find('.ratio-past-title')).toBeNull();
        click('.kc-panel-action[data-key="back"]');
        await app.fixture.whenStable();
        refresh();

        expect(app.router.url).toBe('/panel');
        expect(find('ratio-past-conversation')).toBeNull();
        expect(find<HTMLElement>('#ratio-panel-conversation')!.hidden).toBe(false);
      });

      it('shows the current conversation as usual when it is that one', async () => {
        await look(true);

        expect(find('ratio-past-conversation')).toBeNull();
        expect(find<HTMLElement>('#ratio-panel-conversation')!.hidden).toBe(false);
      });

      it('turns to the current conversation when the bar sends a request', async () => {
        await look();
        read(answered(FIRST, 'an earlier answer'));

        accept(SECOND);
        await app.fixture.whenStable();
        refresh();
        read(answered(SECOND, 'new'));

        expect(find('ratio-past-conversation')).toBeNull();
        expect(app.router.url).toBe('/panel');
      });
    });

    it('has the settings opened in the main window, by name', () => {
      app.fixture.debugElement.query(By.directive(PanelPageComponent)).componentInstance.openSettings('app-link');

      expect(chat.open).toHaveBeenCalledExactlyOnceWith('settings', 'app-link');
    });
  });
});
