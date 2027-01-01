// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { KcLinkedSignInService, KcShellSignOutHost, KcShellSignOutService, KcSignInPhaseName, SessionStateName } from '@cogiart/common/auth';
import { ConversationChannelService } from '../../application/panel/conversation-channel.service';
import { FakeSessionState } from '../../testing/fake-session-state.testing';
import { mountRatioApp, RatioApp } from '../../testing/ratio-app.testing';
import { composerOf } from '../../testing/request-composer.testing';
import { fakeShellSignals, hostedShellHost, shellSignalsProvider } from '../../testing/shell-host.testing';

const SPEECH_STATUS_URL = '/api/speech/status';

describe('the sign-in of the bar inside the client', () => {
  let signals: ReturnType<typeof fakeShellSignals>;
  let app: RatioApp;
  let takesPart: boolean;
  let signOutHost: KcShellSignOutHost | null;
  const linked = {
    takesPart: () => takesPart,
    phase: signal<KcSignInPhaseName>('needs-person'),
    open: vi.fn(() => Promise.resolve(false)),
    retryQuietly: vi.fn(() => Promise.resolve(false)),
    signIn: vi.fn(() => Promise.resolve(false)),
  };
  const signOut = {
    holding: signal(false),
    start: vi.fn((host: KcShellSignOutHost) => {
      signOutHost = host;
      return () => undefined;
    }),
  };

  beforeEach(() => {
    vi.clearAllMocks();
    linked.retryQuietly.mockImplementation(() => Promise.resolve(false));
    takesPart = true;
    signOutHost = null;
    signals = fakeShellSignals();
  });

  afterEach(() => TestBed.inject(HttpTestingController).match(SPEECH_STATUS_URL));

  const mount = async (state: SessionStateName, hosted = true): Promise<FakeSessionState> => {
    const session = new FakeSessionState(state);
    app = await mountRatioApp(session, '/bar', [
      ...(hosted ? [hostedShellHost()] : []),
      shellSignalsProvider(signals),
      { provide: KcLinkedSignInService, useValue: linked },
      { provide: KcShellSignOutService, useValue: signOut },
    ]);
    return session;
  };
  const settle = async (): Promise<void> => {
    TestBed.tick();
    await app.fixture.whenStable();
    app.fixture.detectChanges();
  };
  const click = (): void => (app.element.querySelector('#ratio-bar-sign-in') as HTMLButtonElement).click();
  const composerHidden = (): boolean => (app.element.querySelector('ratio-request-composer') as HTMLElement).hasAttribute('hidden');

  it('asks silently once when it loads without a session', async () => {
    await mount('SignedOut');

    expect(linked.open).toHaveBeenCalledTimes(1);
    expect(linked.retryQuietly).not.toHaveBeenCalled();
  });

  it('is usable at once after a silent sign-in, keeps the draft and tells the panel', async () => {
    const session = await mount('SignedOut');
    const announced = vi.spyOn(TestBed.inject(ConversationChannelService), 'announceSignedIn');
    composerOf(app.fixture).draft.set('unsent words');
    linked.retryQuietly.mockImplementation(() => {
      session.onLoad = 'SignedIn';
      return Promise.resolve(true);
    });

    window.dispatchEvent(new Event('focus'));
    await settle();

    expect(composerHidden()).toBe(false);
    expect(composerOf(app.fixture).draft()).toBe('unsent words');
    expect(announced).toHaveBeenCalledTimes(1);
  });

  it('stays signed out after a signed-out answer and asks once per focus', async () => {
    await mount('SignedOut');

    window.dispatchEvent(new Event('focus'));
    await settle();

    expect(linked.retryQuietly).toHaveBeenCalledTimes(1);
    expect(composerHidden()).toBe(true);
  });

  it('does not ask on focus while it has a session', async () => {
    await mount('SignedIn');

    window.dispatchEvent(new Event('focus'));
    await settle();

    expect(linked.retryQuietly).not.toHaveBeenCalled();
  });

  it('signs in visibly on the button instead of opening the app window', async () => {
    await mount('SignedOut');

    click();

    expect(linked.signIn).toHaveBeenCalledTimes(1);
    expect(signals.login).not.toHaveBeenCalled();
  });

  it('leads to the setup through the shell, not to the sign-in', async () => {
    await mount('SetupRequired');

    click();

    expect(signals.login).toHaveBeenCalledTimes(1);
    expect(linked.signIn).not.toHaveBeenCalled();
  });

  it('keeps the old way where the client takes no part', async () => {
    takesPart = false;
    await mount('SignedOut');

    window.dispatchEvent(new Event('focus'));
    click();

    expect(signals.login).toHaveBeenCalledTimes(1);
    expect(linked.open).not.toHaveBeenCalled();
    expect(linked.retryQuietly).not.toHaveBeenCalled();
  });

  it('gives the client its sign-out: ends the session, then shows it and empties panel and composer', async () => {
    const session = await mount('SignedIn');
    const announced = vi.spyOn(TestBed.inject(ConversationChannelService), 'announceSignedOut');
    session.onLoad = 'SignedOut';
    composerOf(app.fixture).draft.set('unsent words');

    signOutHost?.showSignedOut();
    await settle();

    expect(announced).toHaveBeenCalledTimes(1);
    expect(composerHidden()).toBe(true);
    expect(composerOf(app.fixture).draft()).toBe('');
    signOutHost?.endSession().subscribe();
    TestBed.inject(HttpTestingController).expectOne('/api/session/logout').flush(null);
  });

  it('shows the confirmed sign-out although the state cannot be read after it', async () => {
    await mount('SignedIn');
    expect(composerHidden()).toBe(false);

    signOutHost?.showSignedOut();
    await settle();

    expect(composerHidden()).toBe(true);
  });

  it('empties itself but tells nobody when it only heard of the end', async () => {
    const session = await mount('SignedIn');
    const channel = TestBed.inject(ConversationChannelService);
    const announced = vi.spyOn(channel, 'announceSignedOut');
    let emptied = 0;
    channel.emptied.subscribe(() => emptied++);
    session.onLoad = 'SignedOut';
    composerOf(app.fixture).draft.set('unsent words');

    signOutHost?.showSignedOut(true);
    await settle();

    expect(announced).not.toHaveBeenCalled();
    expect(emptied).toBe(1);
    expect(composerHidden()).toBe(true);
    expect(composerOf(app.fixture).draft()).toBe('');
  });

  it('asks nothing in a plain browser', async () => {
    await mount('SignedIn', false);

    window.dispatchEvent(new Event('focus'));
    await settle();

    expect(linked.open).not.toHaveBeenCalled();
    expect(linked.retryQuietly).not.toHaveBeenCalled();
  });
});
