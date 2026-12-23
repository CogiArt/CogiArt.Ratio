// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The main page's microphone while the owner is elsewhere: it stays mounted on other pages and behind a past conversation, so a
 * recording ends there (its words stay in the field) and the space bar opens no microphone.
 */
import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SpeechCorrectionOutcome } from '@cogiart/common/speech';
import { AudioCaptureService } from '@cogiart/common/speech/media/audio-capture.service';
import { conversationChannelProvider, fakeConversationChannel } from '../../../testing/conversation-channel.testing';
import { fakeAudioCapture } from '../../../testing/fake-audio-capture.testing';
import { fakeSpeechOutput, speechOutputProvider } from '../../../testing/fake-speech-output.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { composerOf } from '../../../testing/request-composer.testing';
import { MainPageComponent } from './main-page.component';

const TALK_MODE_KEY = 'ratio.talk-mode';
const SPEECH_STATUS = { engine: 'Local', ready: true, reason: null, chosenModel: 'Ready' };

const WAYS_AWAY = [
  ['another page', 'visible', false],
  ['a past conversation', 'view', 'past'],
] as const;

describe('the microphone of the main page while the owner is elsewhere', () => {
  let fixture: ComponentFixture<MainPageComponent>;
  let http: HttpTestingController;
  let capture: ReturnType<typeof fakeAudioCapture>;

  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'] });
    localStorage.setItem(TALK_MODE_KEY, 'on');
    capture = fakeAudioCapture();
    TestBed.configureTestingModule({
      imports: [MainPageComponent],
      providers: [
        ...ratioTestProviders(),
        provideRouter([]),
        speechOutputProvider(fakeSpeechOutput()),
        conversationChannelProvider(fakeConversationChannel()),
        { provide: AudioCaptureService, useValue: capture },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(MainPageComponent);
    refresh();
    http.expectOne('/api/speech/status').flush(SPEECH_STATUS);
    refresh();
  });

  afterEach(() => {
    localStorage.removeItem(TALK_MODE_KEY);
    vi.useRealTimers();
  });

  const refresh = (): void => {
    TestBed.tick();
    fixture.detectChanges();
  };
  const leave = (input: string, value: unknown): void => {
    fixture.componentRef.setInput(input, value);
    refresh();
  };
  const pressSpace = (): void => {
    document.body.dispatchEvent(new KeyboardEvent('keydown', { key: ' ', bubbles: true }));
    refresh();
  };

  it('opens with Space on the current conversation (the control of the tests below)', () => {
    pressSpace();

    expect(capture.start).toHaveBeenCalled();
    composerOf(fixture).speech.cancel();
  });

  describe.each(WAYS_AWAY)('after going to %s', (_name, input, value) => {
    it('opens no microphone with Space', () => {
      leave(input, value);

      pressSpace();

      expect(capture.start).not.toHaveBeenCalled();
    });

    it('ends a running recording and keeps its words in the field', async () => {
      const speech = composerOf(fixture).speech;
      speech.toggle();
      await vi.advanceTimersByTimeAsync(0);
      refresh();
      expect(speech.phase()).toBe('recording');

      leave(input, value);

      expect(speech.phase()).toBe('sending');
      expect(capture.stop).toHaveBeenCalledTimes(1);
      expect(capture.release).not.toHaveBeenCalled();
      http
        .expectOne((request) => request.url.endsWith('/speech/transcribe'))
        .flush({ text: 'and remind me', beforeCleanup: null, correction: SpeechCorrectionOutcome.SKIPPED });
      refresh();
      expect(composerOf(fixture).draft()).toBe('and remind me');
    });

    it('drops a recording that is still starting', () => {
      capture.start.mockImplementation(() => new Promise<string>(() => undefined));
      const speech = composerOf(fixture).speech;
      speech.toggle();
      refresh();
      expect(speech.phase()).toBe('starting');

      leave(input, value);

      expect(speech.phase()).toBe('idle');
      expect(capture.release).toHaveBeenCalled();
    });
  });
});
