// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { ConversationsStore } from './application/conversations/conversations.store';
import { RatioNotifier } from './presentation/toast/ratio-notifier';
import { conversationChannelProvider, fakeConversationChannel } from './testing/conversation-channel.testing';
import { FakeSessionState } from './testing/fake-session-state.testing';
import { mountRatioApp } from './testing/ratio-app.testing';
import { composerOf } from './testing/request-composer.testing';

describe('AppComponent routing and session', () => {
  it('shows the sign-in page, with the wanted page as return URL, when signed out', async () => {
    const { element, router } = await mountRatioApp(new FakeSessionState('SignedOut'), '/memory');
    expect(router.url).toBe('/login?returnUrl=%2Fmemory');
    expect(element.querySelector('kc-sign-in-card')).not.toBeNull();
    expect(element.querySelector('ratio-main-page')).toBeNull();
  });

  it('shows nothing of the overview to someone who is not signed in', async () => {
    const { element, router } = await mountRatioApp(new FakeSessionState('SignedOut'), '/overview');
    expect(router.url).toBe('/login?returnUrl=%2Foverview');
    expect(element.querySelector('ratio-overview-page')).toBeNull();
  });

  it('shows the setup page when no owner exists', async () => {
    const { element, router } = await mountRatioApp(new FakeSessionState('SetupRequired'), '/ratio');
    expect(router.url).toBe('/setup');
    expect(element.querySelector('kc-setup-card')).not.toBeNull();
    expect(element.querySelector('ratio-main-page')).toBeNull();
  });

  it('asks the API once for an unknown state and sends a signed-in owner from the root to the overview', async () => {
    const session = new FakeSessionState(null);
    session.onLoad = 'SignedIn';
    const { element, router } = await mountRatioApp(session, '/');
    expect(session.loads).toBe(1);
    expect(router.url).toBe('/overview');
    expect(element.querySelector('ratio-overview-page')).not.toBeNull();
  });

  it('sends an unknown route to the overview', async () => {
    const { router } = await mountRatioApp(new FakeSessionState('SignedIn'), '/nothing/here');
    expect(router.url).toBe('/overview');
  });

  it('does not show the sign-in page to a signed-in owner', async () => {
    const { router } = await mountRatioApp(new FakeSessionState('SignedIn'), '/login');
    expect(router.url).toBe('/overview');
  });

  it('shows the loading state with a retry when the API does not answer, and retries', async () => {
    const session = new FakeSessionState(null);
    session.onLoad = null;
    session.errorKey.set('ratio.session.retry');
    const { fixture, element, router } = await mountRatioApp(session, '/ratio');
    expect(router.url).toBe('/login?returnUrl=%2Fratio');
    expect(element.querySelector('#ratio-session-loading')).not.toBeNull();
    expect(element.querySelector('kc-sign-in-card')).toBeNull();
    const loadsBefore = session.loads;

    session.onLoad = 'SignedOut';
    (element.querySelector('#ratio-session-retry') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(session.loads).toBe(loadsBefore + 1);
    expect(element.querySelector('kc-sign-in-card')).not.toBeNull();
  });

  it('leads a signed-in owner whose session ends to the sign-in page with the page he or she was on', async () => {
    const { fixture, session, router } = await mountRatioApp(new FakeSessionState('SignedIn'), '/memory');
    session.set('SignedOut');
    TestBed.tick();
    await fixture.whenStable();
    expect(router.url).toBe('/login?returnUrl=%2Fmemory');
  });

  it('leads from the sign-in page to the page the owner wanted once the sign-in succeeded', async () => {
    const session = new FakeSessionState('SignedOut');
    const { fixture, router } = await mountRatioApp(session, '/memory');
    expect(router.url).toBe('/login?returnUrl=%2Fmemory');
    session.set('SignedIn');
    TestBed.tick();
    await fixture.whenStable();
    expect(router.url).toBe('/memory');
  });

  it('leads from the settings to the setup page when the owner is gone, and back to the sign-in when the setup is not needed', async () => {
    const { fixture, session, router } = await mountRatioApp(new FakeSessionState('SignedIn'), '/settings');
    session.set('SetupRequired');
    TestBed.tick();
    await fixture.whenStable();
    expect(router.url).toBe('/setup');
    session.set('SignedOut');
    TestBed.tick();
    await fixture.whenStable();
    expect(router.url).toBe('/login');
  });

  describe('on the page the house comes back to', () => {
    it.each(['SignedOut', 'SetupRequired', 'SignedIn'] as const)('stays while the session is %s', async (state) => {
      const { element, router } = await mountRatioApp(new FakeSessionState(state), '/from-house');
      expect(router.url).toBe('/from-house');
      expect(element.querySelector('kc-house-return')).not.toBeNull();
    });

    it('leaves the way on to that page after a sign-in and tells the other windows once', async () => {
      const channel = fakeConversationChannel();
      const session = new FakeSessionState('SignedOut');
      const { fixture, router } = await mountRatioApp(session, '/from-house', [conversationChannelProvider(channel)]);

      session.set('SignedIn');
      TestBed.tick();
      session.set('SignedIn');
      TestBed.tick();
      await fixture.whenStable();

      expect(router.url).toBe('/from-house');
      expect(channel.announceSignedIn).toHaveBeenCalledExactlyOnceWith();
    });
  });

  it('leads from the sign-in page back to the confirmation the sign-in was asked for', async () => {
    const session = new FakeSessionState('SignedOut');
    const back = '/modal/confirm?id=request-1&ref=run-1&window=1&back=1';
    const { element, fixture, router } = await mountRatioApp(session, `/login?returnUrl=${encodeURIComponent(back)}`);
    session.set('SignedIn');
    TestBed.tick();
    await fixture.whenStable();
    expect(router.url).toBe(back);
    expect(element.querySelector('kc-confirm-page')).not.toBeNull();
  });

  it.each(['SignedOut', 'SetupRequired', 'SignedIn'] as const)('stays on the confirmation while the session is %s', async (state) => {
    const { element, router } = await mountRatioApp(new FakeSessionState(state), '/modal/confirm?ref=run-1');
    expect(router.url).toBe('/modal/confirm?ref=run-1');
    expect(element.querySelector('kc-confirm-page')).not.toBeNull();
  });

  it('loads the server preferences once the owner is signed in', async () => {
    const session = new FakeSessionState('SignedOut');
    const { loadPreferences, fixture } = await mountRatioApp(session, '/ratio');
    expect(loadPreferences).not.toHaveBeenCalled();
    session.set('SignedIn');
    TestBed.tick();
    await fixture.whenStable();
    expect(loadPreferences).toHaveBeenCalledTimes(1);
  });

  describe('the other windows', () => {
    it('hear that the owner signed in here, the event only', async () => {
      const channel = fakeConversationChannel();
      const session = new FakeSessionState('SignedOut');
      const { fixture } = await mountRatioApp(session, '/memory', [conversationChannelProvider(channel)]);
      expect(channel.announceSignedIn).not.toHaveBeenCalled();

      session.set('SignedIn');
      TestBed.tick();
      await fixture.whenStable();

      expect(channel.announceSignedIn).toHaveBeenCalledExactlyOnceWith();
    });

    it('hear nothing from a window that was signed in all along', async () => {
      const channel = fakeConversationChannel();
      await mountRatioApp(new FakeSessionState('SignedIn'), '/ratio', [conversationChannelProvider(channel)]);

      expect(channel.announceSignedIn).not.toHaveBeenCalled();
    });

    it('lead this one to the sign-in when one of them has ended the session', async () => {
      const { fixture, session, router } = await mountRatioApp(new FakeSessionState('SignedIn'), '/memory');
      const loads = session.loads;
      session.onLoad = 'SignedOut';
      const other = new BroadcastChannel('ratio.sign-out');

      other.postMessage('signed-out');
      await vi.waitFor(() => expect(session.loads).toBe(loads + 1));
      other.close();
      TestBed.tick();
      await fixture.whenStable();

      expect(router.url).toBe('/login?returnUrl=%2Fmemory');
    });

    it('leave this one as it is when the owner has signed in again since', async () => {
      const { fixture, session, router } = await mountRatioApp(new FakeSessionState('SignedIn'), '/ratio');
      const loads = session.loads;
      const store = TestBed.inject(ConversationsStore);
      store.query.set('invented search');
      const emptied = vi.spyOn(store, 'reset');
      composerOf(fixture).draft.set('unsent words');
      const other = new BroadcastChannel('ratio.sign-out');

      other.postMessage('signed-out');
      await vi.waitFor(() => expect(session.loads).toBe(loads + 1));
      other.close();
      TestBed.tick();
      await fixture.whenStable();

      expect(router.url).toBe('/ratio');
      expect(emptied).not.toHaveBeenCalled();
      expect(composerOf(fixture).draft()).toBe('unsent words');
    });

    it('take nothing from this one when they tell of a sign-in', async () => {
      const { fixture, session, router } = await mountRatioApp(new FakeSessionState('SignedIn'), '/ratio');
      const loads = session.loads;
      composerOf(fixture).draft.set('unsent words');
      const other = new BroadcastChannel('ratio.sign-out');

      other.postMessage('signed-in');
      await vi.waitFor(() => expect(session.loads).toBe(loads + 1));
      other.close();
      TestBed.tick();
      await fixture.whenStable();

      expect(router.url).toBe('/ratio');
      expect(composerOf(fixture).draft()).toBe('unsent words');
    });

    it('read the state again when another window signed in', async () => {
      const channel = fakeConversationChannel();
      const session = new FakeSessionState('SignedOut');
      const { fixture, router } = await mountRatioApp(session, '/memory', [conversationChannelProvider(channel)]);
      const loads = session.loads;

      session.onLoad = 'SignedIn';
      channel.signedIn.next();
      TestBed.tick();
      await fixture.whenStable();

      expect(session.loads).toBe(loads + 1);
      expect(router.url).toBe('/memory');
    });
  });

  describe('toasts', () => {
    it.each([
      ['SignedIn', '/ratio'],
      ['SignedOut', '/login'],
      ['SetupRequired', '/setup'],
    ] as const)('mounts the toast host exactly once while the session is %s', async (state, url) => {
      const { element } = await mountRatioApp(new FakeSessionState(state), url);
      expect(element.querySelectorAll('kc-toasts').length).toBe(1);
    });

    it('shows a library confirmation as a polite status toast and an error as an alert', async () => {
      const { fixture, element } = await mountRatioApp(new FakeSessionState('SignedIn'), '/ratio');
      const notifier = TestBed.inject(RatioNotifier);

      notifier.success('common.saved');
      notifier.error('ratio.memory.error.failed');
      fixture.detectChanges();

      const toasts = Array.from(element.querySelectorAll<HTMLElement>('ngb-toast'));
      expect(toasts.map((toast) => toast.getAttribute('role'))).toEqual(['status', 'alert']);
      expect(element.querySelector('#ratio-status')).toBeNull();
    });
  });
});
