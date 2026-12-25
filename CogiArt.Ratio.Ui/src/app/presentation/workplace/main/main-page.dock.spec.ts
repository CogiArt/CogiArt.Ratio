// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The request composer in the shared bar dock (kc-bar-dock) of the browser: the one input of the page with grip and fold, without the
 * conversation toggle of the client window; what folding locks and when the bar cannot be folded or unfolds by itself.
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
import { RUN_A, workingRun } from '../../../testing/run-fixtures.testing';
import { hostedShellHost } from '../../../testing/shell-host.testing';
import { MainPageComponent } from './main-page.component';

const COLLAPSED_KEY = 'ratio.assistant-bar-collapsed';
const TALK_MODE_KEY = 'ratio.talk-mode';
const SPEECH_STATUS = { engine: 'Local', ready: true, reason: null, chosenModel: 'Ready' };

describe('the request composer in the bar dock', () => {
  let fixture: ComponentFixture<MainPageComponent>;
  let capture: ReturnType<typeof fakeAudioCapture>;

  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const find = <T extends Element = HTMLElement>(selector: string): T | null => element().querySelector<T>(selector);
  const refresh = (): void => {
    TestBed.tick();
    fixture.detectChanges();
  };
  const pressSpace = (): void => {
    document.body.dispatchEvent(new KeyboardEvent('keydown', { key: ' ', bubbles: true }));
    refresh();
  };
  const fold = (): void => {
    find<HTMLButtonElement>('.kc-bar-fold')!.click();
    refresh();
  };

  const create = (options: { hosted?: boolean } = {}): void => {
    capture = fakeAudioCapture();
    TestBed.configureTestingModule({
      imports: [MainPageComponent],
      providers: [
        ...ratioTestProviders(),
        provideRouter([]),
        speechOutputProvider(fakeSpeechOutput()),
        conversationChannelProvider(fakeConversationChannel()),
        { provide: AudioCaptureService, useValue: capture },
        ...(options.hosted ? [hostedShellHost()] : []),
      ],
    });
    fixture = TestBed.createComponent(MainPageComponent);
    refresh();
    for (const request of TestBed.inject(HttpTestingController).match('/api/speech/status')) request.flush(SPEECH_STATUS);
    refresh();
  };

  beforeEach(() => {
    localStorage.clear();
    localStorage.setItem(TALK_MODE_KEY, 'on');
  });

  afterEach(() => localStorage.clear());

  it('is the only input of the page, in the dock, with grip and fold and no conversation toggle', () => {
    create();

    expect(element().querySelectorAll('textarea, ratio-request-composer')).toHaveLength(2);
    expect(find('kc-bar-dock ratio-request-composer #ratio-chat-input')).not.toBeNull();
    expect(find('.kc-bar-grip')).not.toBeNull();
    expect(find<HTMLButtonElement>('.kc-bar-fold')?.disabled).toBe(false);
    expect(find('.kc-bar-conversation')).toBeNull();
    expect(find('#ratio-bar-settings')).toBeNull();
    expect(find('.kc-bar-row')?.classList.contains('kc-bar-row-multiline')).toBe(true);
  });

  it('has no dock inside the client shell', () => {
    create({ hosted: true });

    expect(find('kc-bar-dock')).toBeNull();
    expect(find('ratio-request-composer')).toBeNull();
  });

  it('folds to a round button, keeps the unsent words and opens no microphone with Space until unfolded', () => {
    create();
    composerOf(fixture).draft.set('unsent words');

    fold();

    expect(find('.kc-bar-dock-bubble')).not.toBeNull();
    expect(localStorage.getItem(COLLAPSED_KEY)).toBe('collapsed');
    pressSpace();
    expect(capture.start).not.toHaveBeenCalled();

    find<HTMLButtonElement>('.kc-bar-dock-bubble')!.click();
    refresh();

    expect(composerOf(fixture).draft()).toBe('unsent words');
    expect(localStorage.getItem(COLLAPSED_KEY)).toBeNull();
  });

  it('cannot be folded while a recording runs or a request is at work', async () => {
    create();
    composerOf(fixture).speech.toggle();
    refresh();
    expect(find<HTMLButtonElement>('.kc-bar-fold')?.disabled).toBe(true);

    composerOf(fixture).speech.cancel();
    refresh();
    fixture.componentInstance.runs.set([workingRun(RUN_A, 1)]);
    refresh();

    expect(find<HTMLButtonElement>('.kc-bar-fold')?.disabled).toBe(true);
  });

  it('unfolds by itself when a request starts to work, so its cancel button shows', () => {
    localStorage.setItem(COLLAPSED_KEY, 'collapsed');
    create();
    expect(find('.kc-bar-dock-bubble')).not.toBeNull();

    fixture.componentInstance.runs.set([workingRun(RUN_A, 1)]);
    refresh();

    expect(find('.kc-bar-dock-bubble')).toBeNull();
    expect(find('.kc-bar-stop')).not.toBeNull();
  });

  it.each([
    ['another page', 'visible', false],
    ['a past conversation', 'view', 'past'],
    ['the list', 'view', 'list'],
  ])('keeps the composer usable on %s and hides only the content of the page', (_name, input, value) => {
    create();

    fixture.componentRef.setInput(input, value);
    refresh();

    expect(find('ratio-request-composer')!.closest('[hidden]')).toBeNull();
    expect(find('#ratio-conversation')!.closest('[hidden]')).not.toBeNull();
    pressSpace();
    expect(capture.start).toHaveBeenCalled();
    composerOf(fixture).speech.cancel();
  });
});
