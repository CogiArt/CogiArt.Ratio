// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The limits of hold-Space-to-talk on the main page with the bar dock: it never talks while another control has the focus, never
 * records while the recognition is not allowed or not usable (and asks for no download and no consent by itself), and a recording
 * stays visibly indicated while the owner is on another page.
 */
import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AudioCaptureService } from '@cogiart/common/speech/media/audio-capture.service';
import { conversationChannelProvider, fakeConversationChannel } from '../../../testing/conversation-channel.testing';
import { fakeAudioCapture } from '../../../testing/fake-audio-capture.testing';
import { fakeSpeechOutput, speechOutputProvider } from '../../../testing/fake-speech-output.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { composerOf } from '../../../testing/request-composer.testing';
import { MainPageComponent } from './main-page.component';

const TALK_MODE_KEY = 'ratio.talk-mode';
const READY = { engine: 'Local', ready: true, reason: null, chosenModel: 'Ready' };

const NOT_USABLE = [
  ['a cloud service waits for consent', { engine: 'Cloud', ready: false, reason: null, chosenModel: 'Ready', cloudConsentNeeded: true }],
  ['no local service is chosen', { engine: 'Local', ready: false, reason: 'NoLocalService', chosenModel: 'Ready' }],
  ['the chosen model is not there', { engine: 'Local', ready: false, reason: null, chosenModel: 'Missing' }],
  ['the local service does not answer', { engine: 'Local', ready: false, reason: 'Unreachable', chosenModel: 'Ready' }],
] as const;

const OTHER_CONTROLS = [
  ['an input', '<input type="text">'],
  ['a checkbox', '<input type="checkbox">'],
  ['a textarea', '<textarea></textarea>'],
  ['a contenteditable element', '<div contenteditable="true"><span>words</span></div>'],
  ['a button', '<button type="button"><span>go</span></button>'],
  ['a link', '<a href="#"><span>go</span></a>'],
] as const;

describe('the limits of hold-Space-to-talk on the main page', () => {
  let fixture: ComponentFixture<MainPageComponent>;
  let http: HttpTestingController;
  let capture: ReturnType<typeof fakeAudioCapture>;
  let outside: HTMLElement;

  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const refresh = (): void => {
    TestBed.tick();
    fixture.detectChanges();
  };
  const pressSpace = (target: Element): KeyboardEvent => {
    const event = new KeyboardEvent('keydown', { key: ' ', bubbles: true, cancelable: true });
    target.dispatchEvent(event);
    refresh();
    return event;
  };

  const create = (status: object | null = READY): void => {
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
    document.body.appendChild(fixture.nativeElement);
    refresh();
    if (status) for (const request of http.match('/api/speech/status')) request.flush(status);
    refresh();
  };

  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'] });
    localStorage.clear();
    localStorage.setItem(TALK_MODE_KEY, 'on');
    outside = document.createElement('div');
    document.body.appendChild(outside);
  });

  afterEach(() => {
    outside.remove();
    element().remove();
    localStorage.clear();
    vi.useRealTimers();
  });

  it('talks from the page itself (the control of the tests below)', () => {
    create();

    expect(pressSpace(document.body).defaultPrevented).toBe(true);

    expect(capture.start).toHaveBeenCalled();
    composerOf(fixture).speech.cancel();
  });

  it.each(OTHER_CONTROLS)('leaves Space alone on %s', async (_name, html) => {
    create();
    outside.innerHTML = html;
    const control = outside.firstElementChild as HTMLElement;

    for (const target of [control, control.firstElementChild ?? control]) {
      expect(pressSpace(target).defaultPrevented).toBe(false);
    }
    await vi.advanceTimersByTimeAsync(1000);

    expect(capture.start).not.toHaveBeenCalled();
  });

  it.each(['.kc-bar-grip', '.kc-bar-fold', '.kc-bar-microphone', '#ratio-chat-new'])('leaves Space alone on the button %s of the page', async (selector) => {
    create();
    const button = element().querySelector(selector)!;
    expect(button).not.toBeNull();

    expect(pressSpace(button).defaultPrevented).toBe(false);
    await vi.advanceTimersByTimeAsync(1000);

    expect(capture.start).not.toHaveBeenCalled();
  });

  it.each(NOT_USABLE)('records nothing and asks for nothing while %s', async (_name, status) => {
    create(status);

    pressSpace(document.body);
    pressSpace(element().querySelector('#ratio-chat-input')!);
    await vi.advanceTimersByTimeAsync(1000);

    expect(capture.start).not.toHaveBeenCalled();
    expect(http.match((request) => request.method !== 'GET' && request.url.startsWith('/api/speech'))).toHaveLength(0);
  });

  it('records nothing while the status is not known yet', async () => {
    create(null);

    pressSpace(document.body);
    await vi.advanceTimersByTimeAsync(1000);

    expect(capture.start).not.toHaveBeenCalled();
  });

  it('records nothing while the owner has not switched the talk mode on', async () => {
    localStorage.removeItem(TALK_MODE_KEY);
    create();

    pressSpace(document.body);
    await vi.advanceTimersByTimeAsync(1000);

    expect(capture.start).not.toHaveBeenCalled();
  });

  it.each([
    ['another page', 'visible', false],
    ['a past conversation', 'view', 'past'],
    ['the list', 'view', 'list'],
  ])('keeps a recording visibly indicated on %s', async (_name, input, value) => {
    create();
    pressSpace(document.body);
    await vi.advanceTimersByTimeAsync(0);
    refresh();
    expect(composerOf(fixture).speech.phase()).toBe('recording');

    fixture.componentRef.setInput(input, value);
    refresh();

    for (const selector of ['.kc-bar-level', '.kc-bar-microphone[aria-pressed="true"]']) {
      const indication = element().querySelector(selector);
      expect(indication).not.toBeNull();
      expect(indication!.closest('[hidden]')).toBeNull();
    }
    expect(element().querySelector<HTMLButtonElement>('.kc-bar-fold')!.disabled).toBe(true);
    composerOf(fixture).speech.cancel();
  });
});
