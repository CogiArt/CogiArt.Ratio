// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The hosted bar in a client shell that only hides it on a fold and never loads it anew (contract 2, keepsOnFold): what a reload used
 * to give has to happen when the window is hidden and shown again.
 */
import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { AudioCaptureService } from '@cogiart/common/speech/media/audio-capture.service';
import { EMPTY_RUN_MEMORY } from '../../domain/constants/memory.constants';
import { conversationChannelProvider, fakeConversationChannel } from '../../testing/conversation-channel.testing';
import { FakeSessionState } from '../../testing/fake-session-state.testing';
import { beforeInput, inputEvent } from '../../testing/input-events.testing';
import { mountRatioApp, RatioApp } from '../../testing/ratio-app.testing';
import { composerOf } from '../../testing/request-composer.testing';
import { fakeShellSignals, hostedShellHost, shellSignalsProvider } from '../../testing/shell-host.testing';

const RUN_ID = '11111111-1111-1111-1111-111111111111';
const SPEECH_STATUS_URL = '/api/speech/status';
const view = { id: RUN_ID, status: 'Answered', stopReason: 'None', messages: [], messageCount: 0, pending: [], notices: [], callNotices: [], memory: EMPTY_RUN_MEMORY };

describe('the hosted bar after a fold that only hides it', () => {
  let app: RatioApp;
  let visibility: DocumentVisibilityState;
  let capture: {
    start: ReturnType<typeof vi.fn>;
    stop: ReturnType<typeof vi.fn>;
    release: ReturnType<typeof vi.fn>;
    keepAll: ReturnType<typeof vi.fn>;
    session: ReturnType<typeof signal<number | null>>;
    muted: ReturnType<typeof signal<boolean>>;
    busy: ReturnType<typeof vi.fn>;
  };

  beforeEach(() => {
    visibility = 'visible';
    Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => visibility });
    const session = signal<number | null>(null);
    capture = {
      start: vi.fn(async () => {
        session.set(1);
        return 'started';
      }),
      stop: vi.fn(() => {
        session.set(null);
        return { samples: new Float32Array(1600).fill(0.1), sampleRate: 16000, quiet: false };
      }),
      release: vi.fn(() => session.set(null)),
      keepAll: vi.fn(),
      session,
      muted: signal(false),
      busy: vi.fn(() => session() !== null),
    };
  });

  afterEach(() => {
    Reflect.deleteProperty(document, 'visibilityState');
    TestBed.inject(HttpTestingController).match(() => true);
  });

  const mount = async (session = new FakeSessionState('SignedIn')): Promise<void> => {
    app = await mountRatioApp(session, '/bar', [
      hostedShellHost(),
      shellSignalsProvider(fakeShellSignals()),
      conversationChannelProvider(fakeConversationChannel()),
      { provide: AudioCaptureService, useValue: capture },
    ]);
  };
  const find = <T extends HTMLElement>(selector: string): T | null => app.element.querySelector<T>(selector);
  const refresh = (): void => {
    TestBed.tick();
    app.fixture.detectChanges();
  };
  const changeVisibility = (state: DocumentVisibilityState): void => {
    visibility = state;
    document.dispatchEvent(new Event('visibilitychange'));
    refresh();
  };
  const reopen = (): void => {
    changeVisibility('hidden');
    changeVisibility('visible');
  };
  const field = (): HTMLTextAreaElement => find<HTMLTextAreaElement>('#ratio-chat-input') as HTMLTextAreaElement;
  const type = (text: string): void => {
    field().dispatchEvent(beforeInput('insertText', text));
    field().value = text;
    field().dispatchEvent(inputEvent('insertText', text));
    refresh();
  };
  const submit = (): void => {
    type('Hello');
    (find<HTMLButtonElement>('ratio-request-composer .kc-bar-send') as HTMLButtonElement).click();
    refresh();
  };
  const answerRun = (body: object, options?: { status: number; statusText: string }): void => {
    TestBed.inject(HttpTestingController).expectOne('/api/runs').flush(body, options);
    refresh();
  };

  it('keeps the unsent text and puts the focus back into the field', async () => {
    await mount();
    type('half a thought');
    (find<HTMLButtonElement>('ratio-request-composer .kc-bar-fold') as HTMLButtonElement).focus();

    reopen();

    expect(field().value).toBe('half a thought');
    expect(document.activeElement).toBe(field());
  });

  it('keeps the answer shown, because the shell opens the panel again with the bar', async () => {
    await mount();
    (find<HTMLButtonElement>('ratio-request-composer .kc-bar-conversation') as HTMLButtonElement).click();
    (find<HTMLButtonElement>('ratio-request-composer .kc-bar-fold') as HTMLButtonElement).click();

    reopen();

    expect(find('ratio-request-composer .kc-bar-conversation')!.classList.contains('tone-active')).toBe(true);
  });

  it('drops the hint of a waiting card, which may be decided by now, and keeps the text', async () => {
    await mount();
    submit();
    answerRun({ code: 'ConfirmationWaiting', waitingRunId: RUN_ID }, { status: 409, statusText: 'Conflict' });
    expect(find('#ratio-chat-error')).not.toBeNull();

    reopen();

    expect(find('#ratio-chat-error')).toBeNull();
    expect(field().value).toBe('Hello');
  });

  it('keeps the hint of a failure the fold changes nothing about', async () => {
    await mount();
    submit();
    answerRun({}, { status: 500, statusText: 'Server Error' });

    reopen();

    expect(find('#ratio-chat-error')?.textContent).toContain('ratio.error.failed');
  });

  it('continues the conversation the server names when it is shown again', async () => {
    await mount();
    submit();
    answerRun(view);
    reopen();
    TestBed.inject(HttpTestingController)
      .match('/api/runs/current')
      .forEach((request) => request.flush(null, { status: 204, statusText: 'No Content' }));
    refresh();

    submit();

    expect(TestBed.inject(HttpTestingController).expectOne('/api/runs').request.body.continueRunId).toBeNull();
  });

  it('shows the signed-out state when the session ended while it was folded', async () => {
    const session = new FakeSessionState('SignedIn');
    await mount(session);
    changeVisibility('hidden');
    session.onLoad = 'SignedOut';

    changeVisibility('visible');

    expect(find('ratio-bar-access-frame')).not.toBeNull();
    expect((find('ratio-request-composer') as HTMLElement).hasAttribute('hidden')).toBe(true);
  });

  it('ends a running recording when it is hidden', async () => {
    await mount();
    TestBed.inject(HttpTestingController)
      .match(SPEECH_STATUS_URL)
      .filter((request) => !request.cancelled)
      .forEach((request) => request.flush({ engine: 'Local', ready: true, reason: null, chosenModel: 'Ready' }));
    const speech = composerOf(app.fixture).speech;
    speech.toggle();
    await app.fixture.whenStable();
    expect(speech.phase()).toBe('recording');

    changeVisibility('hidden');

    expect(speech.phase()).not.toBe('recording');
    expect(capture.stop).toHaveBeenCalledTimes(1);
  });
});
