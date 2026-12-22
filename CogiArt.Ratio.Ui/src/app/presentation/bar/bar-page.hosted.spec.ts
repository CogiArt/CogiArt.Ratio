// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { KC_SPEECH_SETTINGS_OPENER } from '@cogiart/common/core';
import { SessionStateName } from '@cogiart/common/auth';
import { NEVER, Observable } from 'rxjs';
import { SettingsRequestService } from '../../application/speech/settings-request.service';
import { EMPTY_RUN_MEMORY } from '../../domain/constants/memory.constants';
import { FakeSessionState } from '../../testing/fake-session-state.testing';
import { beforeInput, inputEvent } from '../../testing/input-events.testing';
import { mountRatioApp, RatioApp } from '../../testing/ratio-app.testing';
import { composerOf } from '../../testing/request-composer.testing';
import { fakeShellSignals, hostedShellHost, shellSignalsProvider } from '../../testing/shell-host.testing';

const RUN_ID = '55555555-5555-5555-5555-555555555555';
const SPEECH_STATUS_URL = '/api/speech/status';

class SilentSessionState extends FakeSessionState {
  override load(): Observable<never> {
    this.loads++;
    return NEVER;
  }
}

describe('the bar page inside the client shell', () => {
  let signals: ReturnType<typeof fakeShellSignals>;
  let app: RatioApp;
  let visibility: DocumentVisibilityState;

  beforeEach(() => {
    signals = fakeShellSignals();
    visibility = 'visible';
    Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => visibility });
  });

  afterEach(() => {
    Reflect.deleteProperty(document, 'visibilityState');
    TestBed.inject(HttpTestingController).match(SPEECH_STATUS_URL);
  });

  const mount = async (session: FakeSessionState): Promise<void> => {
    app = await mountRatioApp(session, '/bar', [hostedShellHost(), shellSignalsProvider(signals)]);
  };
  const find = <T extends HTMLElement>(selector: string): T | null => app.element.querySelector<T>(selector);
  const click = (selector: string): void => {
    (find<HTMLButtonElement>(selector) as HTMLButtonElement).click();
    refresh();
  };
  const refresh = (): void => {
    TestBed.tick();
    app.fixture.detectChanges();
  };
  const composerField = (): HTMLTextAreaElement => find<HTMLTextAreaElement>('#ratio-chat-input') as HTMLTextAreaElement;
  const composerHidden = (): boolean => (find('ratio-request-composer') as HTMLElement).hasAttribute('hidden');
  const inComposer = <T extends HTMLElement>(selector: string): T | null => find<T>(`ratio-request-composer ${selector}`);
  const pressGrip = (button: number): void => {
    inComposer('.kc-bar-grip')!.dispatchEvent(new MouseEvent('mousedown', { button, bubbles: true }));
  };
  const escapeFromField = (): void => {
    composerField().dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
  };
  const sendRequest = (answer = true): void => {
    const field = composerField();
    field.dispatchEvent(beforeInput('insertText', 'Hello'));
    field.value = 'Hello';
    field.dispatchEvent(inputEvent('insertText', 'Hello'));
    refresh();
    click('ratio-request-composer .kc-bar-send');
    if (!answer) return;
    TestBed.inject(HttpTestingController)
      .expectOne('/api/runs')
      .flush({ id: RUN_ID, status: 'Answered', stopReason: 'None', messages: [], messageCount: 0, pending: [], notices: [], callNotices: [], memory: EMPTY_RUN_MEMORY });
    refresh();
  };

  describe('ready', () => {
    it.each<[string, FakeSessionState]>([
      ['while the API never answers', new SilentSessionState()],
      ['signed out', new FakeSessionState('SignedOut')],
      ['signed in', new FakeSessionState('SignedIn')],
    ])('is signalled once, %s', async (_name, session) => {
      await mount(session);

      expect(signals.ready).toHaveBeenCalledTimes(1);
    });

    it('checks the session at the start also when the app already knows it, without an error', async () => {
      const errors = vi.spyOn(console, 'error');
      const session = new FakeSessionState('SignedIn');

      await mount(session);

      expect(session.loads).toBe(1);
      expect(errors).not.toHaveBeenCalled();
      errors.mockRestore();
    });
  });

  describe('access', () => {
    it.each<[SessionStateName, string]>([
      ['SignedOut', 'ratio.bar.sign-in-needed'],
      ['SetupRequired', 'ratio.bar.setup-needed'],
    ])('stays on /bar while %s, says so and offers the sign-in through the shell', async (state, text) => {
      await mount(new FakeSessionState(state));

      expect(app.router.url).toBe('/bar');
      expect(find('#ratio-bar-access')?.textContent).toContain(text);
      expect(composerHidden()).toBe(true);
      click('#ratio-bar-sign-in');
      expect(signals.login).toHaveBeenCalledTimes(1);
      expect(app.router.url).toBe('/bar');
    });

    it('shows an API that does not answer with a retry', async () => {
      const session = new FakeSessionState(null);
      session.onLoad = null;
      session.errorKey.set('x');
      await mount(session);

      expect(find('#ratio-bar-access')?.textContent).toContain('ratio.bar.unreachable');
      session.onLoad = 'SignedIn';
      session.errorKey.set(null);
      click('#ratio-bar-retry');

      expect(find('#ratio-bar-access')).toBeNull();
      expect(composerHidden()).toBe(false);
    });

    it('shows that it is loading while the first answer is missing', async () => {
      await mount(new SilentSessionState());

      expect(find('#ratio-bar-access')?.textContent).toContain('ratio.bar.loading');
    });

    it('keeps the bar window on /bar when the session ends, and keeps the draft', async () => {
      const session = new FakeSessionState('SignedIn');
      await mount(session);
      composerOf(app.fixture).draft.set('unsent words');

      session.set('SignedOut');
      refresh();
      await app.fixture.whenStable();
      expect(app.router.url).toBe('/bar');
      expect(composerHidden()).toBe(true);

      session.set('SetupRequired');
      refresh();
      await app.fixture.whenStable();
      expect(app.router.url).toBe('/bar');

      session.set('SignedIn');
      refresh();
      expect(composerHidden()).toBe(false);
      expect(composerOf(app.fixture).draft()).toBe('unsent words');
    });

    it('closes the microphone when the session ends, because the field it would write into is gone', async () => {
      const session = new FakeSessionState('SignedIn');
      await mount(session);
      const cancel = vi.spyOn(composerOf(app.fixture).speech, 'cancel');

      session.set('SignedOut');
      refresh();

      expect(cancel).toHaveBeenCalled();
    });

    it('still leads the text window to the sign-in page when the session ends on another page', async () => {
      const session = new FakeSessionState('SignedIn');
      await mount(session);
      await app.go('/settings');

      session.set('SignedOut');
      refresh();
      await app.fixture.whenStable();

      expect(app.router.url).toBe('/login?returnUrl=%2Fsettings');
    });

    it.each([
      ['the window gets the focus', () => window.dispatchEvent(new Event('focus'))],
      ['the page becomes visible', () => document.dispatchEvent(new Event('visibilitychange'))],
    ])('notices a sign-in elsewhere when %s', async (_name, happen) => {
      const session = new FakeSessionState('SignedOut');
      await mount(session);
      session.onLoad = 'SignedIn';

      happen();
      refresh();

      expect(composerHidden()).toBe(false);
      expect(document.activeElement).toBe(composerField());
    });

    it('offers grip and fold also while signed out', async () => {
      await mount(new FakeSessionState('SignedOut'));
      const frame = find('ratio-bar-access-frame') as HTMLElement;

      frame.querySelector('.kc-bar-grip')!.dispatchEvent(new MouseEvent('mousedown', { button: 0, bubbles: true }));
      (frame.querySelector('.kc-bar-fold') as HTMLButtonElement).click();
      frame.querySelector('#ratio-bar-sign-in')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));

      expect(signals.drag).toHaveBeenCalledTimes(1);
      expect(signals.close).toHaveBeenCalledTimes(1);
      expect(signals.escape).toHaveBeenCalledTimes(1);
    });
  });

  describe('controls', () => {
    beforeEach(async () => mount(new FakeSessionState('SignedIn')));

    it('drags on a press of the primary button on the grip only', () => {
      pressGrip(2);
      expect(signals.drag).not.toHaveBeenCalled();
      pressGrip(0);
      expect(signals.drag).toHaveBeenCalledTimes(1);
    });

    it('closes with the fold control', () => {
      click('ratio-request-composer .kc-bar-fold');
      expect(signals.close).toHaveBeenCalledTimes(1);
    });

    it('signals Escape once', () => {
      escapeFromField();
      expect(signals.escape).toHaveBeenCalledTimes(1);
    });

    it('toggles the answer with the conversation toggle', () => {
      click('ratio-request-composer .kc-bar-conversation');
      expect(signals.toggleAnswer).toHaveBeenCalledTimes(1);
      expect(inComposer('.kc-bar-conversation')?.getAttribute('aria-expanded')).toBe('true');
    });

    it('opens the settings with the gear', () => {
      click('#ratio-bar-settings');
      expect(signals.openSettings).toHaveBeenCalledTimes(1);
    });

    it('opens the settings from the speech hint instead of routing', () => {
      const opener = app.fixture.debugElement.query((node) => node.name === 'ratio-request-composer').injector.get(KC_SPEECH_SETTINGS_OPENER);

      opener();

      expect(signals.openSettings).toHaveBeenCalledTimes(1);
      expect(TestBed.inject(SettingsRequestService).requested()).toBeNull();
    });

    it('shows a failure as one line with the whole text as its title', () => {
      sendRequest(false);
      TestBed.inject(HttpTestingController).expectOne('/api/runs').flush({}, { status: 500, statusText: 'Server Error' });
      app.fixture.detectChanges();

      const status = find('.ratio-chat-status') as HTMLElement;
      expect(status.classList.contains('ratio-chat-status-line')).toBe(true);
      expect(find('#ratio-chat-error')?.getAttribute('title')).toBe('ratio.error.failed');
    });

    it('keeps a pasted block to one line with the whole text as its title, which fits the shell window', () => {
      composerOf(app.fixture).takeForeign({ before: '', inserted: 'A long pasted letter', after: '', beforeRuns: [], afterRuns: [] });
      refresh();

      expect(find('#ratio-chat-segments')!.classList.contains('ratio-chat-segments-line')).toBe(true);
      expect(find('.ratio-chat-segment-text')!.getAttribute('title')).toBe('A long pasted letter');
    });

    it('signals the accepted run and adds no line under the bar, which would not fit the shell window', () => {
      sendRequest();

      expect(signals.sent.mock.calls).toEqual([[RUN_ID]]);
      expect(find('#ratio-bar-started')).toBeNull();
      expect(find('#ratio-bar-open')).toBeNull();
      expect(app.router.url).toBe('/bar');
    });
  });
});

describe('the bar page in a plain browser', () => {
  it('has no shell control, sends no signal and asks the session nothing on focus', async () => {
    const signals = fakeShellSignals();
    const app = await mountRatioApp(new FakeSessionState('SignedIn'), '/bar', [shellSignalsProvider(signals)]);

    window.dispatchEvent(new Event('focus'));
    Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => 'visible' });
    try {
      document.dispatchEvent(new Event('visibilitychange'));
    } finally {
      Reflect.deleteProperty(document, 'visibilityState');
    }

    for (const absent of ['.kc-bar-grip', '.kc-bar-fold', '.kc-bar-conversation', '#ratio-bar-settings', 'ratio-bar-access-frame']) {
      expect(app.element.querySelector(absent), absent).toBeNull();
    }
    for (const [name, signal] of Object.entries(signals)) {
      if (name !== 'ready') expect(signal, name).not.toHaveBeenCalled();
    }
    expect(app.session.loads).toBe(0);
    TestBed.inject(HttpTestingController).match(SPEECH_STATUS_URL);
  });
});
