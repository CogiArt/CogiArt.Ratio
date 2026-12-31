// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Who reads Ratio's answer aloud: the window that sent the request (the bar, or the main page in a plain browser) and no other; a
 * recording, a stop command and leaving end it, and nothing said can decide a confirmation card.
 */
import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { KcBarOrigin } from '@cogiart/common/bar';
import { SpeechCorrectionOutcome, SpeechInputPreferencesService } from '@cogiart/common/speech';
import { AudioCaptureService } from '@cogiart/common/speech/media/audio-capture.service';
import { MicrophoneAccessService } from '@cogiart/common/speech/media/microphone-access.service';
import { POLL_INTERVAL_MS } from '../domain/constants/run.constants';
import { EMPTY_RUN_MEMORY } from '../domain/constants/memory.constants';
import { RunView } from '../domain/models/runs/run-view.interface';
import { conversationChannelProvider, fakeConversationChannel } from '../testing/conversation-channel.testing';
import { fakeAudioCapture } from '../testing/fake-audio-capture.testing';
import { fakeSpeechOutput, speechOutputProvider } from '../testing/fake-speech-output.testing';
import { beforeInput, inputEvent } from '../testing/input-events.testing';
import { ratioTestProviders } from '../testing/ratio-test-providers.testing';
import { composerOf } from '../testing/request-composer.testing';
import { answeredRun, RUN_A, waitingRun, workingRun } from '../testing/run-fixtures.testing';
import { warningLine } from '../testing/warning-fixtures.testing';
import { BarPageComponent } from './bar/bar-page.component';
import { MainPageComponent } from './workplace/main/main-page.component';

describe.each([
  ['the bar', BarPageComponent],
  ['the main page of a plain browser', MainPageComponent],
] as const)('reading aloud on %s', (_name, page) => {
  let output: ReturnType<typeof fakeSpeechOutput>;
  let channel: ReturnType<typeof fakeConversationChannel>;
  let fixture: ComponentFixture<BarPageComponent | MainPageComponent>;
  let element: HTMLElement;
  let http: HttpTestingController;
  let capture: ReturnType<typeof fakeAudioCapture>;

  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'] });
    output = fakeSpeechOutput();
    channel = fakeConversationChannel();
    capture = fakeAudioCapture();
    TestBed.configureTestingModule({
      imports: [page],
      providers: [...ratioTestProviders(), provideRouter([]), speechOutputProvider(output), conversationChannelProvider(channel), { provide: AudioCaptureService, useValue: capture }],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent<BarPageComponent | MainPageComponent>(page);
    element = fixture.nativeElement as HTMLElement;
    refresh();
  });

  afterEach(() => {
    vi.useRealTimers();
    localStorage.clear();
  });

  const refresh = (): void => {
    TestBed.tick();
    fixture.detectChanges();
  };
  const send = (run: RunView = workingRun(RUN_A, 1)): void => {
    const field = element.querySelector('#ratio-chat-input') as HTMLTextAreaElement;
    field.dispatchEvent(beforeInput('insertText', 'Hi'));
    field.value = 'Hi';
    field.dispatchEvent(inputEvent('insertText', 'Hi'));
    refresh();
    (element.querySelector('.kc-bar-send') as HTMLButtonElement).click();
    expect(output.prepare).toHaveBeenCalledTimes(1);
    http.expectOne((request) => request.method === 'POST' && request.url === '/api/runs').flush(run);
    refresh();
  };
  const reads = () => http.match((request) => request.method === 'GET' && request.url === `/api/runs/${RUN_A}`);
  const tickPolls = (run: RunView): void => {
    vi.advanceTimersByTime(POLL_INTERVAL_MS);
    reads().forEach((request) => request.flush(run));
    refresh();
  };

  it('reads the answer of its own request once', () => {
    send();

    tickPolls(answeredRun(RUN_A, 1, 'Here you go.'));
    tickPolls(answeredRun(RUN_A, 1, 'Here you go.'));

    expect(output.said()).toEqual(['Here you go.']);
  });

  it('stays silent when spoken replies are off', () => {
    output.enabled.set(false);

    send();
    tickPolls(answeredRun(RUN_A, 1, 'Here you go.'));

    expect(output.said()).toEqual([]);
  });

  describe('while a warning is read', () => {
    const readWarning = (): void => {
      let stopped: (heard: 'stopped') => void = () => undefined;
      output.whenHeard.mockReturnValue(new Promise((resolve) => (stopped = resolve)));
      output.stop.mockImplementation(() => stopped('stopped'));
      send();
      tickPolls({ ...waitingRun(RUN_A, 1), calls: [warningLine('WarningsFailed')] });
      output.speaking.set(true);
      refresh();
    };

    it.each<[string, () => void]>([
      ['the button that stops the voice', () => (element.querySelector('#ratio-chat-voice-stop') as HTMLButtonElement).click()],
      ['Escape', () => composerOf(fixture).onEscape()],
      ['a recording', () => void composerOf(fixture).speech.toggle()],
    ])('does not mark it as unheard when the person ends it by %s', async (_way, end) => {
      readWarning();

      end();
      refresh();
      await vi.advanceTimersByTimeAsync(0);

      expect(output.stop).toHaveBeenCalled();
      expect(channel.announceWarningUnheard).not.toHaveBeenCalled();
    });

    it('marks it as unheard when the page goes away', async () => {
      readWarning();

      fixture.destroy();
      await vi.advanceTimersByTimeAsync(0);

      expect(channel.announceWarningUnheard).toHaveBeenCalledExactlyOnceWith(RUN_A);
    });
  });

  it('stops the voice and drops the answer when a recording begins', () => {
    send();
    const speech = composerOf(fixture).speech;
    output.stop.mockClear();

    void speech.toggle();
    refresh();

    expect(output.stop).toHaveBeenCalled();
    tickPolls(answeredRun(RUN_A, 1, 'Here you go.'));
    expect(output.said()).toEqual([]);
  });

  const type = (text: string): void => {
    const field = element.querySelector('#ratio-chat-input') as HTMLTextAreaElement;
    field.dispatchEvent(beforeInput('insertText', text));
    field.value = text;
    field.dispatchEvent(inputEvent('insertText', text));
    refresh();
  };

  const isPost = (request: { method: string; url: string }) => request.method === 'POST' && request.url === '/api/runs';
  const hint = () => element.querySelector('#ratio-chat-send-held');
  const sendByButton = (): void => (element.querySelector('.kc-bar-send') as HTMLButtonElement).click();
  const sendByEnter = (): void => {
    const field = element.querySelector('#ratio-chat-input') as HTMLTextAreaElement;
    field.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
    field.dispatchEvent(new KeyboardEvent('keyup', { key: 'Enter', bubbles: true }));
  };
  const record = async () => {
    const speech = composerOf(fixture).speech;
    speech.toggle();
    await vi.advanceTimersByTimeAsync(0);
    refresh();
    expect(speech.phase()).toBe('recording');
    return speech;
  };
  const recognise = (text: string): void => {
    http
      .expectOne((request) => request.url.endsWith('/speech/transcribe'))
      .flush({ text, beforeCleanup: null, correction: SpeechCorrectionOutcome.SKIPPED });
    refresh();
  };

  describe.each([
    ['the send button', sendByButton],
    ['Enter', sendByEnter],
  ] as const)('sending with %s while a recording is not done', (_way, submit) => {
    it('sends nothing, finishes the recording, and the second send carries the spoken words', async () => {
      type('Hi ');
      const speech = await record();

      submit();
      refresh();

      expect(speech.phase()).toBe('sending');
      expect(capture.release).not.toHaveBeenCalled();
      expect(http.match(isPost)).toEqual([]);
      expect(output.prepare).not.toHaveBeenCalled();
      expect(hint()?.textContent).toContain('ratio.chat.send-held');

      submit();
      refresh();
      expect(http.match(isPost)).toEqual([]);

      recognise('there');
      expect(composerOf(fixture).draft()).toBe('Hi there');

      submit();
      const post = http.expectOne(isPost);
      expect(post.request.body.segments).toEqual([{ kind: 'Speech', text: 'Hi there' }]);
      post.flush(workingRun(RUN_A, 1));
      refresh();
      expect(hint()).toBeNull();
      tickPolls(answeredRun(RUN_A, 1, 'Here you go.'));
      expect(output.said()).toEqual(['Here you go.']);
    });

    it('drops a recording that is still starting and sends the typed text', async () => {
      let allow: (answer: string) => void = () => undefined;
      capture.start.mockImplementation(() => new Promise<string>((resolve) => (allow = resolve)));
      type('Hi');
      const speech = composerOf(fixture).speech;
      speech.toggle();
      refresh();

      submit();
      refresh();

      expect(speech.phase()).toBe('idle');
      expect(capture.release).toHaveBeenCalled();
      expect(hint()).toBeNull();
      const post = http.expectOne(isPost);
      expect(post.request.body.segments).toEqual([{ kind: 'Speech', text: 'Hi' }]);
      allow('started');
      await vi.advanceTimersByTimeAsync(0);
      expect(speech.phase()).toBe('idle');
      post.flush(workingRun(RUN_A, 1));
    });
  });

  it.each([
    ['the send button', sendByButton],
    ['Enter', sendByEnter],
  ] as const)('stops listening for an interruption with %s, so nothing said right after starts a recording', async (_way, submit) => {
    const access = TestBed.inject(MicrophoneAccessService);
    vi.spyOn(access, 'probe').mockResolvedValue('ok');
    vi.spyOn(access, 'microphoneGranted').mockResolvedValue(true);
    await TestBed.inject(SpeechInputPreferencesService).switchBargeIn(true);
    http
      .match('/api/speech/status')
      .filter((request) => !request.cancelled)
      .forEach((request) => request.flush({ engine: 'Local', ready: true, reason: null, chosenModel: 'Ready' }));
    output.prepare.mockImplementation(() => output.answering.set(false));
    const speech = composerOf(fixture).speech;
    type('Hi');
    output.answering.set(true);
    refresh();
    await vi.advanceTimersByTimeAsync(0);
    refresh();
    expect(speech.listening()).toBe(true);

    submit();
    refresh();
    const onBlock = (capture.start.mock.calls.at(-1) as unknown[])[4] as (rms: number, blockMs: number) => void;
    Array.from({ length: 10 }, () => onBlock(1, 100));
    refresh();

    expect(speech.phase()).toBe('idle');
    expect(speech.listening()).toBe(false);
    expect(capture.release).toHaveBeenCalled();
    http.expectOne(isPost).flush(workingRun(RUN_A, 1));
  });

  it('opens no microphone while the request is on its way, so nothing said is wiped by its answer', () => {
    const speech = composerOf(fixture).speech;
    const press = () => (element.querySelector('.kc-bar-microphone') as HTMLButtonElement);
    type('Hi');
    http
      .match('/api/speech/status')
      .filter((request) => !request.cancelled)
      .forEach((request) => request.flush({ engine: 'Local', ready: true, reason: null, chosenModel: 'Ready' }));
    refresh();
    expect(press().getAttribute('aria-disabled')).not.toBe('true');

    sendByButton();
    refresh();

    expect(press().getAttribute('aria-disabled')).toBe('true');
    const post = http.expectOne(isPost);
    expect(speech.phase()).toBe('idle');
    post.flush(workingRun(RUN_A, 1));
    refresh();
    expect(press().getAttribute('aria-disabled')).not.toBe('true');
  });

  it('tells the other windows that it records and that it stopped', () => {
    const speech = composerOf(fixture).speech;

    void speech.toggle();
    refresh();
    expect(channel.announceRecordingStarted).toHaveBeenCalledTimes(1);
    expect(channel.announceRecordingEnded).not.toHaveBeenCalled();
    speech.cancel();
    refresh();

    expect(channel.announceRecordingEnded).toHaveBeenCalledTimes(1);
    expect(channel.announceRecordingEnded.mock.calls[0]).toEqual(channel.announceRecordingStarted.mock.calls[0]);
  });

  it('tells the other windows that it stopped when the page ends while it records', () => {
    void composerOf(fixture).speech.toggle();
    refresh();

    fixture.destroy();

    expect(channel.announceRecordingEnded).toHaveBeenCalledTimes(1);
  });

  it('falls silent on Escape in the field', () => {
    send();
    output.stop.mockClear();

    element.querySelector('#ratio-chat-input')?.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    tickPolls(answeredRun(RUN_A, 1, 'Here you go.'));

    expect(output.stop).toHaveBeenCalled();
    expect(output.said()).toEqual([]);
  });

  it('falls silent when another app hands text over', () => {
    send();
    output.stop.mockClear();

    composerOf(fixture).receive([{ kind: 'Pasted', text: 'From elsewhere' }]);
    tickPolls(answeredRun(RUN_A, 1, 'Here you go.'));

    expect(output.stop).toHaveBeenCalled();
    expect(output.said()).toEqual([]);
  });

  it('offers to stop while the voice speaks, and that drops the answer', () => {
    send();
    expect(element.querySelector('#ratio-chat-voice-stop')).toBeNull();
    output.speaking.set(true);
    refresh();

    (element.querySelector('#ratio-chat-voice-stop') as HTMLButtonElement).click();
    tickPolls(answeredRun(RUN_A, 1, 'Here you go.'));

    expect(output.stop).toHaveBeenCalled();
    expect(output.said()).toEqual([]);
  });

  it('falls silent on a sign-out in another window', () => {
    send();
    output.stop.mockClear();

    channel.signedOut.next();
    tickPolls(answeredRun(RUN_A, 1, 'Here you go.'));

    expect(output.stop).toHaveBeenCalled();
    expect(output.said()).toEqual([]);
  });

  it('keeps words that sound like a decision as plain draft text and decides nothing', () => {
    send(waitingRun(RUN_A, 1));
    tickPolls(waitingRun(RUN_A, 1));

    composerOf(fixture).dictated({ text: 'Allow. Erlauben. Yes.', origin: KcBarOrigin.DICTATED } as never);
    refresh();

    expect(http.match((request) => request.url.includes('/confirmations/'))).toEqual([]);
    expect(http.match((request) => request.method === 'POST')).toEqual([]);
    expect(output.spoken).toHaveLength(1);
    expect(output.spoken[0]).toContain('ratio.voice.decide-on-screen');
  });

  it('stops reading when the page ends', () => {
    send();
    output.stop.mockClear();

    fixture.destroy();

    expect(output.stop).toHaveBeenCalled();
  });
});

describe('a run this window did not send', () => {
  it('is never read by the main page, also when it reads a run of the current conversation', async () => {
    const output = fakeSpeechOutput();
    TestBed.configureTestingModule({
      imports: [MainPageComponent],
      providers: [...ratioTestProviders(), provideRouter([]), speechOutputProvider(output), conversationChannelProvider(fakeConversationChannel())],
    });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(MainPageComponent);
    fixture.componentRef.setInput('restores', true);
    fixture.detectChanges();
    TestBed.tick();

    http.expectOne('/api/runs/current').flush({ runIds: [RUN_A] });
    http.expectOne(`/api/runs/${RUN_A}?after=0`).flush({ ...answeredRun(RUN_A, 1, 'Old answer.'), memory: EMPTY_RUN_MEMORY });
    TestBed.tick();

    expect(output.said()).toEqual([]);
  });
});
