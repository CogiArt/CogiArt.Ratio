// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The sender pages with the real voice of CogiArt.Common (only the audio of the browser is a stand-in): a send with spoken replies on
 * ends in a synthesis of the answer on Ratio's own route; with them off nothing is read and nothing is synthesised. In the bar the
 * role icon silences the voice.
 */
import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SpeechOutputController } from '@cogiart/common/speech';
import { POLL_INTERVAL_MS } from '../domain/constants/run.constants';
import { conversationChannelProvider, fakeConversationChannel } from '../testing/conversation-channel.testing';
import { beforeInput, inputEvent } from '../testing/input-events.testing';
import { ratioTestProviders } from '../testing/ratio-test-providers.testing';
import { answeredRun, RUN_A, workingRun } from '../testing/run-fixtures.testing';
import { BarPageComponent } from './bar/bar-page.component';
import { MainPageComponent } from './workplace/main/main-page.component';

const SPEECH_STATUS = { engine: 'Local', ready: true, reason: null, chosenModel: 'Ready' };
const voiceStatus = (spokenReplies: boolean) => ({ ready: true, reason: null, spokenReplies, replyVoice: 'supertonic:F1', models: 'Ready' });
const SYNTHESIZE_URL = '/api/speech/synthesize';

class SilentAudioContext {
  readonly state = 'running';
  readonly destination = {};
  resume = () => Promise.resolve();
  close = () => Promise.resolve();
}

describe.each([
  ['the bar', BarPageComponent],
  ['the main page of a plain browser', MainPageComponent],
] as const)('the real voice on %s', (_name, page) => {
  let fixture: ComponentFixture<BarPageComponent | MainPageComponent>;
  let element: HTMLElement;
  let http: HttpTestingController;

  beforeEach(() => {
    vi.stubGlobal('AudioContext', SilentAudioContext);
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'] });
    TestBed.configureTestingModule({
      imports: [page],
      providers: [...ratioTestProviders(), provideRouter([]), conversationChannelProvider(fakeConversationChannel())],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent<BarPageComponent | MainPageComponent>(page);
    element = fixture.nativeElement as HTMLElement;
    refresh();
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  const refresh = (): void => {
    TestBed.tick();
    fixture.detectChanges();
  };
  const sendWithReplies = (spokenReplies: boolean): void => {
    http.expectOne('/api/speech/status').flush(SPEECH_STATUS);
    refresh();
    http.expectOne('/api/speech/voice').flush(voiceStatus(spokenReplies));
    refresh();
    const field = element.querySelector('#ratio-chat-input') as HTMLTextAreaElement;
    field.dispatchEvent(beforeInput('insertText', 'Hi'));
    field.value = 'Hi';
    field.dispatchEvent(inputEvent('insertText', 'Hi'));
    refresh();
    (element.querySelector('.kc-bar-send') as HTMLButtonElement).click();
    http.expectOne((request) => request.method === 'POST' && request.url === '/api/runs').flush(workingRun(RUN_A, 1));
    refresh();
  };
  const answer = (): void => {
    vi.advanceTimersByTime(POLL_INTERVAL_MS);
    http
      .match((request) => request.method === 'GET' && request.url === `/api/runs/${RUN_A}`)
      .forEach((request) => request.flush(answeredRun(RUN_A, 1, 'Here is your answer.')));
    refresh();
  };

  it('synthesises the answer of its own request', () => {
    sendWithReplies(true);
    answer();

    const request = http.expectOne(SYNTHESIZE_URL);
    expect((request.request.body as { text: string }).text).toBe('Here is your answer.');
  });

  it('neither reads for it nor synthesises with spoken replies off', () => {
    sendWithReplies(false);
    const voice = TestBed.inject(SpeechOutputController);

    expect(voice.enabled()).toBe(false);
    answer();
    http.expectNone(SYNTHESIZE_URL);
  });

  if (page === BarPageComponent) {
    it('drops the answer when the role icon is pressed', () => {
      sendWithReplies(true);

      (fixture.componentInstance as BarPageComponent).pressRoleIcon();
      answer();

      http.expectNone(SYNTHESIZE_URL);
    });
  }
});
