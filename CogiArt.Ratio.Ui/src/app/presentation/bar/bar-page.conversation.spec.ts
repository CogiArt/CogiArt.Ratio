// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { PageShowService } from '../../application/shell/page-show.service';
import { EMPTY_RUN_MEMORY } from '../../domain/constants/memory.constants';
import { conversationChannelProvider, fakeConversationChannel } from '../../testing/conversation-channel.testing';
import { FakeSessionState } from '../../testing/fake-session-state.testing';
import { beforeInput, inputEvent, pasteEvent } from '../../testing/input-events.testing';
import { mountRatioApp, RatioApp } from '../../testing/ratio-app.testing';
import { composerOf } from '../../testing/request-composer.testing';
import { fakeShellSignals, hostedShellHost, shellSignalsProvider } from '../../testing/shell-host.testing';

const FIRST = '11111111-1111-1111-1111-111111111111';
const SECOND = '22222222-2222-2222-2222-222222222222';
const SPEECH_STATUS_URL = '/api/speech/status';
const TALK_MODE_KEY = 'ratio.talk-mode';

const view = (id: string) => ({ id, status: 'Working', stopReason: 'None', messages: [], messageCount: 0, pending: [], notices: [], callNotices: [], memory: EMPTY_RUN_MEMORY });

describe('the bar and the conversation', () => {
  let signals: ReturnType<typeof fakeShellSignals>;
  let channel: ReturnType<typeof fakeConversationChannel>;
  let app: RatioApp;

  beforeEach(() => {
    signals = fakeShellSignals();
    channel = fakeConversationChannel();
  });

  afterEach(() => {
    TestBed.inject(HttpTestingController).match(SPEECH_STATUS_URL);
    localStorage.removeItem(TALK_MODE_KEY);
  });

  const mount = async (session = new FakeSessionState('SignedIn'), hosted = true): Promise<void> => {
    app = await mountRatioApp(session, '/bar', [...(hosted ? [hostedShellHost()] : []), shellSignalsProvider(signals), conversationChannelProvider(channel)]);
  };
  const find = <T extends HTMLElement>(selector: string): T | null => app.element.querySelector<T>(selector);
  const refresh = (): void => {
    TestBed.tick();
    app.fixture.detectChanges();
  };
  const click = (selector: string): void => {
    (find<HTMLButtonElement>(selector) as HTMLButtonElement).click();
    refresh();
  };
  const field = (): HTMLTextAreaElement => find<HTMLTextAreaElement>('#ratio-chat-input') as HTMLTextAreaElement;
  const submit = (text = 'Hello') => {
    field().dispatchEvent(beforeInput('insertText', text));
    field().value = text;
    field().dispatchEvent(inputEvent('insertText', text));
    refresh();
    click('ratio-request-composer .kc-bar-send');
    return TestBed.inject(HttpTestingController).expectOne('/api/runs');
  };
  const accept = (id: string) => {
    const request = submit();
    request.flush(view(id));
    refresh();
    return request.request.body.continueRunId as string | null;
  };
  const shownState = () => find('ratio-request-composer .kc-bar-conversation')!.classList.contains('tone-active');

  it('leaves the signed-out state when another window says the owner signed in, without being shown again', async () => {
    const session = new FakeSessionState('SignedOut');
    await mount(session);
    expect(find('ratio-request-composer')!.hidden).toBe(true);

    session.onLoad = 'SignedIn';
    channel.signedIn.next();
    refresh();

    expect(find('ratio-request-composer')!.hidden).toBe(false);
  });

  describe('a page a run of the bar names', () => {
    const wish = { role: 'conduct', page: 'memory', jump: true };

    beforeEach(async () => mount());

    it('sends what this window can show, typed as every run', () => {
      expect(submit().request.body.pageReach).toBeDefined();
    });

    it('says in the bar that the client could not show it', () => {
      accept(FIRST);
      const pages = TestBed.inject(PageShowService);
      vi.spyOn(pages, 'show').mockResolvedValue();
      vi.spyOn(pages, 'note').mockImplementation((runId) => (runId === FIRST ? 'ratio.guide.failed' : null));
      accept(SECOND);
      accept(FIRST);
      refresh();

      expect(find('#ratio-chat-error')?.textContent).toContain('ratio.guide.failed');
    });

    it('opens it for its own run only, and says so where it only offers it', () => {
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
      accept(FIRST);

      channel.pageWished.next({ runId: SECOND, wish });
      expect(navigate).not.toHaveBeenCalled();

      channel.pageWished.next({ runId: FIRST, wish: { ...wish, jump: false } });
      refresh();
      expect(navigate).not.toHaveBeenCalled();
      expect(find('#ratio-chat-error')?.textContent).toContain('ratio.guide.stayed');
    });
  });

  describe('follow-ups', () => {
    beforeEach(async () => mount());

    it('continues the last run and announces only ids', () => {
      expect(accept(FIRST)).toBeNull();
      expect(accept(SECOND)).toBe(FIRST);

      expect(channel.announceAccepted.mock.calls).toEqual([
        [FIRST, null],
        [SECOND, FIRST],
      ]);
      expect(channel.announceAccepted.mock.invocationCallOrder[0]).toBeLessThan(signals.sent.mock.invocationCallOrder[0]);
    });

    it('keeps the text and the conversation when the run is still working (409)', () => {
      accept(FIRST);
      submit('again').flush({}, { status: 409, statusText: 'Conflict' });
      refresh();

      expect(find('#ratio-chat-error')?.textContent).toContain('ratio.error.busy');
      expect(composerOf(app.fixture).draft()).toBe('again');
      click('ratio-request-composer .kc-bar-send');
      const request = TestBed.inject(HttpTestingController).expectOne('/api/runs');
      expect(request.request.body.continueRunId).toBe(FIRST);
    });

    it('starts afresh after a pruned conversation (404), keeping the text', () => {
      accept(FIRST);
      submit('again').flush({}, { status: 404, statusText: 'Not Found' });
      refresh();

      expect(find('#ratio-chat-error')?.textContent).toContain('ratio.bar.expired');
      expect(composerOf(app.fixture).draft()).toBe('again');
      click('ratio-request-composer .kc-bar-send');
      const request = TestBed.inject(HttpTestingController).expectOne('/api/runs');
      expect(request.request.body.continueRunId).toBeNull();
    });

    it('starts afresh when the panel started a new conversation', () => {
      accept(FIRST);
      channel.cleared.next();

      expect(accept(SECOND)).toBeNull();
    });

    it('does not take up the old conversation when it was cleared while a request was on its way', () => {
      accept(FIRST);
      const request = submit();
      channel.cleared.next();
      request.flush(view(SECOND));
      refresh();

      expect(accept(FIRST)).toBeNull();
    });
  });

  describe('a request refused because a confirmation card waits', () => {
    const refusal = { code: 'ConfirmationWaiting', waitingRunId: SECOND };
    const conflict = { status: 409, statusText: 'Conflict' };

    const typeAndPaste = () => {
      field().dispatchEvent(beforeInput('insertText', 'Typed '));
      field().value = 'Typed ';
      field().dispatchEvent(inputEvent('insertText', 'Typed '));
      field().setSelectionRange(6, 6);
      field().dispatchEvent(pasteEvent('PASTED'));
      refresh();
      click('ratio-request-composer .kc-bar-send');
      return TestBed.inject(HttpTestingController).expectOne('/api/runs');
    };

    it.each([true, false])('keeps the text and its origins and says why (hosted %s)', async (hosted) => {
      await mount(new FakeSessionState('SignedIn'), hosted);
      typeAndPaste().flush(refusal, conflict);
      refresh();

      expect(find('#ratio-chat-error')?.textContent).toContain('ratio.error.confirmation-waiting');
      expect(field().disabled).toBe(false);
      click('ratio-request-composer .kc-bar-send');
      expect(TestBed.inject(HttpTestingController).expectOne('/api/runs').request.body.segments).toEqual([
        { kind: 'Speech', text: 'Typed ' },
        { kind: 'Pasted', text: 'PASTED' },
      ]);
    });

    it('shows the panel with the waiting run inside the shell, never by toggling, and continues that run', async () => {
      await mount();
      accept(FIRST);
      signals.sent.mockClear();

      submit('again').flush(refusal, conflict);
      refresh();

      expect(channel.announceCardWaiting).toHaveBeenCalledOnce();
      expect(channel.announceCardWaiting.mock.invocationCallOrder[0]).toBeLessThan(signals.sent.mock.invocationCallOrder[0]);
      expect(signals.sent).toHaveBeenCalledExactlyOnceWith(SECOND);
      expect(signals.toggleAnswer).not.toHaveBeenCalled();
      expect(shownState()).toBe(true);
      click('ratio-request-composer .kc-bar-send');
      expect(TestBed.inject(HttpTestingController).expectOne('/api/runs').request.body.continueRunId).toBe(SECOND);
    });

    for (const event of ['cardSettled', 'cleared'] as const) {
      it(`drops the hint and keeps the text once the card is gone (${event})`, async () => {
        await mount();
        submit('again').flush(refusal, conflict);
        refresh();

        channel[event].next();
        refresh();

        expect(find('#ratio-chat-error')).toBeNull();
        expect(composerOf(app.fixture).draft()).toBe('again');
      });
    }

    it('keeps another error when a card is gone', async () => {
      await mount();
      submit('again').flush({}, { status: 409, statusText: 'Conflict' });
      refresh();

      channel.cardSettled.next();
      refresh();

      expect(find('#ratio-chat-error')?.textContent).toContain('ratio.error.busy');
    });

    it('signals nothing in a plain browser', async () => {
      await mount(new FakeSessionState('SignedIn'), false);
      submit().flush(refusal, conflict);
      refresh();

      expect(channel.announceCardWaiting).not.toHaveBeenCalled();
      expect(signals.sent).not.toHaveBeenCalled();
    });
  });

  describe('the answer toggle', () => {
    beforeEach(async () => mount());

    const show = () => click('ratio-request-composer .kc-bar-conversation');

    it('is not shown any more after the panel was closed', () => {
      show();
      channel.closed.next();
      refresh();

      expect(shownState()).toBe(false);
      expect(signals.toggleAnswer).toHaveBeenCalledTimes(1);
    });

    it('stays through a fold, because the shell opens the panel again with the bar', () => {
      show();
      click('ratio-request-composer .kc-bar-fold');

      expect(shownState()).toBe(true);
      expect(signals.close).toHaveBeenCalledTimes(1);
    });
  });

  it('resets the answer toggle on Escape from the composer', async () => {
    await mount();
    click('ratio-request-composer .kc-bar-conversation');
    field().dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    refresh();

    expect(shownState()).toBe(false);
  });

  it.each([
    ['escape', false],
    ['fold', true],
  ])('leaves the answer toggle right on %s from the access frame', async (command, shown) => {
    const session = new FakeSessionState('SignedIn');
    await mount(session);
    click('ratio-request-composer .kc-bar-conversation');
    session.set('SignedOut');
    refresh();
    const frame = find('ratio-bar-access-frame') as HTMLElement;
    if (command === 'fold') (frame.querySelector('.kc-bar-fold') as HTMLButtonElement).click();
    else frame.querySelector('#ratio-bar-sign-in')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    session.set('SignedIn');
    refresh();

    expect(shownState()).toBe(shown);
  });

  it('empties the field at once when another window signed out, forgets the run to continue and takes no late answer', async () => {
    await mount();
    accept(FIRST);
    const late = submit('unsent secret');
    app.session.onLoad = 'SignedOut';

    channel.signedOut.next();
    refresh();

    expect(field().value).toBe('');
    expect(late.cancelled).toBe(true);
    app.session.set('SignedIn');
    app.session.onLoad = 'SignedIn';
    refresh();
    expect(accept(SECOND)).toBeNull();
  });

  describe('talking while blocked', () => {
    const pressSpace = async (state: 'SignedIn' | 'SignedOut') => {
      localStorage.setItem(TALK_MODE_KEY, 'on');
      await mount(new FakeSessionState(state));
      const speech = composerOf(app.fixture).speech;
      const talk = vi.spyOn(speech, 'talk').mockImplementation(() => undefined);
      for (const request of TestBed.inject(HttpTestingController).match(SPEECH_STATUS_URL).filter((pending) => !pending.cancelled)) {
        request.flush({ engine: 'Local', ready: true, reason: null, chosenModel: 'Ready' });
      }
      await app.fixture.whenStable();
      refresh();
      document.body.dispatchEvent(new KeyboardEvent('keydown', { key: ' ', bubbles: true }));
      return talk;
    };

    it('starts a recording with Space while signed in (the control of the next test)', async () => {
      expect(await pressSpace('SignedIn')).toHaveBeenCalled();
    });

    it('starts no recording with Space behind the access frame', async () => {
      expect(await pressSpace('SignedOut')).not.toHaveBeenCalled();
    });
  });

  it('neither continues nor announces in a plain browser', async () => {
    await mount(new FakeSessionState('SignedIn'), false);

    accept(FIRST);

    expect(accept(SECOND)).toBeNull();
    expect(channel.announceAccepted).not.toHaveBeenCalled();
  });
});
