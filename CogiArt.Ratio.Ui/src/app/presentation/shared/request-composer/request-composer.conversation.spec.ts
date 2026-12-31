// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The button «Gespräch» of the request composer with the real conversation controller and a fake microphone: when it shows, the notice
 * before the first start, what the mode tells the other windows, and Escape, stop and the end texts.
 */
import { HttpTestingController } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KcFrontService } from '@cogiart/common/frame/outside';
import { ConversationHost, ConversationKeys } from '@cogiart/common/speech';
import { AudioCaptureService } from '@cogiart/common/speech/media/audio-capture.service';
import { SpokenAnswerService } from '../../../application/speech/spoken-answer.service';
import { CONVERSATION_NOTICE_STORAGE_NAME } from '../../../domain/constants/spoken-conversation.constants';
import { conversationChannelProvider, fakeConversationChannel } from '../../../testing/conversation-channel.testing';
import { fakeAudioCapture } from '../../../testing/fake-audio-capture.testing';
import { fakeSpeechOutput, speechOutputProvider } from '../../../testing/fake-speech-output.testing';
import { beforeInput, inputEvent } from '../../../testing/input-events.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { RequestComposerComponent } from './request-composer.component';

const STATUS = { engine: 'Local', ready: true, reason: null, chosenModel: 'Ready', localRecognition: true };
const BUTTON = '#ratio-chat-conversation';
const NOTICE = '#ratio-conversation-notice';
const STATE = '#ratio-chat-conversation-state';
const NOTE = '#ratio-chat-conversation-note';

describe('the conversation button of the request composer', () => {
  let fixture: ComponentFixture<RequestComposerComponent>;
  let channel: ReturnType<typeof fakeConversationChannel>;
  let capture: ReturnType<typeof fakeAudioCapture>;
  let busy: ReturnType<typeof signal<boolean>>;
  let cardOpen: ReturnType<typeof signal<boolean>>;
  let stopRun: ReturnType<typeof vi.fn<() => void>>;
  let escaped: ReturnType<typeof vi.fn<() => void>>;
  let sent: ReturnType<typeof vi.fn<() => void>>;
  let conversationEnds: ReturnType<typeof vi.fn<() => void>>;
  let talks: () => boolean;

  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const find = <T extends HTMLElement>(selector: string): T | null => element().querySelector<T>(selector);
  const refresh = (): void => {
    TestBed.tick();
    fixture.detectChanges();
  };
  const click = (selector: string): void => {
    find<HTMLButtonElement>(selector)!.click();
    refresh();
  };

  const setup = (withHost = true): void => {
    channel = fakeConversationChannel();
    capture = fakeAudioCapture();
    busy = signal(false);
    cardOpen = signal(false);
    stopRun = vi.fn<() => void>();
    escaped = vi.fn<() => void>();
    sent = vi.fn<() => void>();
    conversationEnds = vi.fn<() => void>();
    const answers = { watchRecording: vi.fn(), watchConversation: (asked: () => boolean) => (talks = asked), silenceByPerson: vi.fn(), stoppedByPerson: vi.fn(), conversationBegins: vi.fn(), conversationEnds };
    const host: ConversationHost = { busy, cardOpen, send: () => true, stopRun };
    TestBed.configureTestingModule({
      imports: [RequestComposerComponent],
      providers: [
        ...ratioTestProviders(),
        speechOutputProvider(fakeSpeechOutput()),
        conversationChannelProvider(channel),
        { provide: AudioCaptureService, useValue: capture },
        { provide: SpokenAnswerService, useValue: answers },
      ],
    });
    fixture = TestBed.createComponent(RequestComposerComponent);
    fixture.componentRef.setInput('conversationHost', withHost ? host : null);
    fixture.componentInstance.escaped.subscribe(escaped);
    fixture.componentInstance.submitted.subscribe(sent);
    refresh();
    fixture.componentInstance.speech.refresh();
    TestBed.inject(HttpTestingController)
      .match('/api/speech/status')
      .forEach((request) => request.cancelled || request.flush(STATUS));
    refresh();
  };
  const start = (): void => {
    click(BUTTON);
    click('#ratio-conversation-notice-start');
  };

  beforeEach(() => localStorage.removeItem(`ratio.${CONVERSATION_NOTICE_STORAGE_NAME}`));
  afterEach(() => {
    fixture.destroy();
    localStorage.removeItem(`ratio.${CONVERSATION_NOTICE_STORAGE_NAME}`);
  });

  it('shows the button only where a page gives a host, and not while the composer is locked', () => {
    setup(false);
    expect(find(BUTTON)).toBeNull();
    TestBed.resetTestingModule();

    setup();
    expect(find(BUTTON)!.getAttribute('aria-pressed')).toBe('false');
    fixture.componentRef.setInput('locked', true);
    refresh();
    expect(find(BUTTON)).toBeNull();
  });

  it('shows the notice before the first start and starts only on its own button', () => {
    setup();

    click(BUTTON);

    expect(find(NOTICE)).not.toBeNull();
    expect(capture.start).not.toHaveBeenCalled();

    click('#ratio-conversation-notice-cancel');
    expect(find(NOTICE)).toBeNull();
    expect(capture.start).not.toHaveBeenCalled();

    start();
    expect(find(NOTICE)).toBeNull();
    expect(capture.start).toHaveBeenCalledTimes(1);
    expect(find(BUTTON)!.getAttribute('aria-pressed')).toBe('true');
    expect(find(STATE)!.textContent).toContain('ratio.conversation.state.listening');
  });

  it('tells the voice whether the mode runs, also when it ends before the next render', () => {
    setup();
    expect(talks()).toBe(false);
    start();
    expect(talks()).toBe(true);
    click(BUTTON);

    find<HTMLButtonElement>(BUTTON)!.click();
    expect(talks()).toBe(true);
    find<HTMLButtonElement>(BUTTON)!.click();

    expect(talks()).toBe(false);
  });

  it('starts at once when the notice was read on this device', () => {
    setup();
    start();
    click(BUTTON);
    expect(find(BUTTON)!.getAttribute('aria-pressed')).toBe('false');

    click(BUTTON);

    expect(find(NOTICE)).toBeNull();
    expect(capture.start).toHaveBeenCalledTimes(2);
  });

  it('tells the other windows like a recording while it is on', () => {
    setup();
    start();
    expect(channel.announceRecordingStarted).toHaveBeenCalledTimes(1);

    click(BUTTON);

    expect(channel.announceRecordingEnded).toHaveBeenCalledTimes(1);
  });

  it('keeps Escape away from the page while it is on, and lets it through afterwards', () => {
    setup();
    start();
    busy.set(true);
    refresh();

    find('#ratio-chat-input')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    fixture.componentInstance.onEscape();

    expect(escaped).not.toHaveBeenCalled();
    expect(stopRun).toHaveBeenCalled();
    click(BUTTON);
    fixture.componentInstance.onEscape();
    expect(escaped).toHaveBeenCalledTimes(1);
  });

  it('shows the stop button while it works and ends the answer with it, not the mode', () => {
    setup();
    start();
    busy.set(true);
    refresh();

    click('.kc-bar-stop');

    expect(stopRun).toHaveBeenCalled();
    expect(find(BUTTON)!.getAttribute('aria-pressed')).toBe('true');
  });

  it('says why the mode ended', () => {
    setup();
    start();
    capture.release.mockClear();

    fixture.componentRef.setInput('locked', true);
    refresh();
    fixture.componentRef.setInput('locked', false);
    refresh();
    expect(find(BUTTON)!.getAttribute('aria-pressed')).toBe('false');

    expect(capture.release).toHaveBeenCalled();
    click(BUTTON);
    fixture.componentInstance.speech.toggle();
    refresh();

    expect(find(NOTE)!.textContent).toContain(ConversationKeys.ENDED_TAKEN);
    fixture.componentInstance.speech.cancel();
  });

  it('says so when a locked composer ended the mode', () => {
    setup();
    start();
    capture.release.mockClear();

    fixture.componentRef.setInput('locked', true);
    refresh();
    fixture.componentRef.setInput('locked', false);
    refresh();

    expect(find(NOTE)!.textContent).toContain(ConversationKeys.ENDED_AWAY);
    expect(capture.release).toHaveBeenCalled();
  });

  it('still says why the mode ended after a typed send while it was on', () => {
    setup();
    start();
    const input = find<HTMLTextAreaElement>('#ratio-chat-input')!;
    input.dispatchEvent(beforeInput('insertText', 'typed'));
    input.value = 'typed';
    input.dispatchEvent(inputEvent('insertText', 'typed'));
    refresh();
    click('.kc-bar-send');
    expect(sent).toHaveBeenCalledTimes(1);

    fixture.componentInstance.speech.toggle();
    refresh();

    expect(find(NOTE)!.textContent).toContain(ConversationKeys.ENDED_TAKEN);
    fixture.componentInstance.speech.cancel();
  });

  it('ends when another window takes the microphone, says so and leaves the running answer alone', () => {
    setup();
    start();
    capture.release.mockClear();
    busy.set(true);
    refresh();

    channel.recordingStarted.next('another-window');
    refresh();

    expect(find(BUTTON)!.getAttribute('aria-pressed')).toBe('false');
    expect(find(NOTE)!.textContent).toContain(ConversationKeys.ENDED_TAKEN);
    expect(stopRun).not.toHaveBeenCalled();
    expect(capture.release).toHaveBeenCalled();
  });

  it('ends and releases the microphone when the app is no longer in front, as after a switch to another app in a frame', () => {
    setup();
    start();
    capture.release.mockClear();

    TestBed.inject(KcFrontService).set(false);
    refresh();

    expect(capture.release).toHaveBeenCalled();
    expect(find(NOTE)!.textContent).toContain(ConversationKeys.ENDED_AWAY);
    TestBed.inject(KcFrontService).set(true);
    refresh();
    expect(find(BUTTON)!.getAttribute('aria-pressed')).toBe('false');
  });

  it('tells the spoken answer that the mode ended', () => {
    setup();
    start();
    expect(conversationEnds).not.toHaveBeenCalled();

    click(BUTTON);

    expect(conversationEnds).toHaveBeenCalledTimes(1);
  });

  it('announces that it waits for a click', () => {
    setup();
    start();

    cardOpen.set(true);
    refresh();

    expect(find('#ratio-chat-conversation-announce')!.textContent).toContain('ratio.conversation.state.awaiting-click');
  });

  it('puts the focus on the button after the notice was answered', () => {
    setup();

    click(BUTTON);
    click('#ratio-conversation-notice-cancel');
    expect(document.activeElement?.id).toBe('ratio-chat-conversation');

    start();
    expect(document.activeElement?.id).toBe('ratio-chat-conversation');
  });

  it('keeps the live state words away from a screen reader, and announces the waiting card and the end', () => {
    setup();
    start();
    const announcer = (): HTMLElement => find('#ratio-chat-conversation-announce')!;

    expect(announcer().getAttribute('role')).toBe('status');
    expect(announcer().textContent!.trim()).toBe('');
    expect(find(STATE)!.getAttribute('role')).toBeNull();

    cardOpen.set(true);
    busy.set(true);
    TestBed.tick();
    capture.roll();
    refresh();
    fixture.componentRef.setInput('locked', true);
    refresh();
    fixture.componentRef.setInput('locked', false);
    refresh();

    expect(announcer().textContent).toContain(ConversationKeys.ENDED_AWAY);
    expect(find(NOTE)!.getAttribute('role')).toBeNull();
  });
});
