// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { CARD_HOLD_MS } from '../../../domain/constants/run.constants';
import { fakeSpeechOutput, speechOutputProvider } from '../../../testing/fake-speech-output.testing';
import { fakeArgumentsLayout } from '../../../testing/arguments-layout.testing';
import { answeredRun, CARD_A, CARD_B, CURRENT_URL, RUN_A, RUN_B, waitingRun } from '../../../testing/run-fixtures.testing';
import { ConversationLogComponent } from './conversation-log.component';

const HEIGHT = 500;

describe('the scrolling of the conversation', () => {
  let restoreLayout: () => void;

  beforeEach(() => {
    restoreLayout = fakeArgumentsLayout();
  });

  afterEach(() => restoreLayout());

  function render() {
    TestBed.configureTestingModule({
      imports: [ConversationLogComponent, TranslateModule.forRoot()],
      providers: [provideHttpClient(), provideHttpClientTesting(), speechOutputProvider(fakeSpeechOutput()), RunConversationService],
    });
    const fixture = TestBed.createComponent(ConversationLogComponent);
    const conversation = TestBed.inject(RunConversationService);
    const log = (fixture.nativeElement as HTMLElement).querySelector('#ratio-chat-log') as HTMLElement;
    Object.defineProperty(log, 'scrollHeight', { value: HEIGHT, configurable: true });
    const show = () => {
      TestBed.tick();
      fixture.detectChanges();
    };
    const approve = (card: string) => log.querySelector<HTMLButtonElement>('#ratio-confirm-' + card + ' .ratio-confirm-approve')!;
    return { conversation, log, show, approve };
  }

  it('blocks the buttons for a moment when a restore puts an older run above a card', () => {
    vi.useFakeTimers();
    const { conversation, show, approve } = render();
    const http = TestBed.inject(HttpTestingController);
    conversation.append(waitingRun(RUN_B, 2, CARD_B));
    show();
    vi.advanceTimersByTime(CARD_HOLD_MS);
    show();
    expect(approve(CARD_B).disabled).toBe(false);
    expect(approve(CARD_B).getAttribute('aria-disabled')).toBeNull();

    conversation.restore();
    show();
    expect(approve(CARD_B).disabled).toBe(true);
    http.expectOne(CURRENT_URL).flush({ runIds: [RUN_A, RUN_B] });
    http.expectOne((request) => request.url === '/api/runs/' + RUN_A).flush(answeredRun(RUN_A, 1));
    http.expectOne((request) => request.url === '/api/runs/' + RUN_B).flush({ ...waitingRun(RUN_B, 2, CARD_B), messages: [] });
    show();
    expect(approve(CARD_B).disabled).toBe(true);
    approve(CARD_B).click();

    vi.advanceTimersByTime(CARD_HOLD_MS);
    show();

    expect(approve(CARD_B).disabled).toBe(false);
    expect(approve(CARD_B).getAttribute('aria-disabled')).toBeNull();
    expect(document.activeElement).not.toBe(approve(CARD_B));
    http.verify();
    vi.useRealTimers();
  });

  it('keeps the buttons blocked while the restore reads a shown card again', () => {
    vi.useFakeTimers();
    const { conversation, show, approve } = render();
    const http = TestBed.inject(HttpTestingController);
    conversation.append(waitingRun(RUN_A, 1, CARD_A));
    show();
    vi.advanceTimersByTime(CARD_HOLD_MS);

    conversation.restore();
    http.expectOne(CURRENT_URL).flush({ runIds: [RUN_A] });
    show();

    expect(approve(CARD_A).disabled).toBe(true);
    http.expectOne((request) => request.url === '/api/runs/' + RUN_A).flush({ ...waitingRun(RUN_A, 1, CARD_A), messages: [] });
    show();
    expect(approve(CARD_A).disabled).toBe(false);
    expect(approve(CARD_A).getAttribute('aria-disabled')).toBeNull();
    vi.useRealTimers();
  });

  it.each(['Enter', ' '])('takes a repeating %j keydown away from both buttons of a card, a first press stays', (key) => {
    const { conversation, log, show } = render();
    conversation.append(waitingRun(RUN_A, 1, CARD_A));
    show();
    const press = (selector: string, repeat: boolean) => {
      const event = new KeyboardEvent('keydown', { key, repeat, bubbles: true, cancelable: true });
      log.querySelector('#ratio-confirm-' + CARD_A + ' ' + selector)!.dispatchEvent(event);
      return event.defaultPrevented;
    };

    for (const selector of ['.ratio-confirm-approve', '.ratio-confirm-decline']) {
      expect(press(selector, true)).toBe(true);
      expect(press(selector, false)).toBe(false);
    }
  });

  it('cancels a Space release on a button of a card whose Space went down elsewhere', () => {
    const { conversation, log, show } = render();
    conversation.append(waitingRun(RUN_A, 1, CARD_A));
    show();
    const fire = (selector: string, type: string): boolean => {
      const event = new KeyboardEvent(type, { key: ' ', bubbles: true, cancelable: true });
      log.querySelector('#ratio-confirm-' + CARD_A + ' ' + selector)!.dispatchEvent(event);
      return event.defaultPrevented;
    };

    for (const selector of ['.ratio-confirm-approve', '.ratio-confirm-decline']) {
      expect(fire(selector, 'keyup')).toBe(true);
      fire(selector, 'keydown');
      expect(fire(selector, 'keyup')).toBe(false);
    }
  });

  it('follows new content while no card is shown', () => {
    const { conversation, log, show } = render();

    conversation.append(answeredRun(RUN_A, 1));
    show();

    expect(log.scrollTop).toBe(HEIGHT);
  });

  it('brings the first card into view and then stays where the owner is aiming', () => {
    const { conversation, log, show } = render();
    conversation.append(waitingRun(RUN_A, 1, CARD_A));
    show();
    expect(log.scrollTop).toBe(HEIGHT);
    log.scrollTop = 100;

    conversation.append(waitingRun(RUN_B, 2, CARD_B));
    show();

    expect(log.scrollTop).toBe(100);
  });

  describe('a waiting card out of sight', () => {
    let resized: (width: number, height: number) => void;

    beforeEach(() => {
      vi.useFakeTimers();
      vi.stubGlobal(
        'ResizeObserver',
        class {
          constructor(callback: ResizeObserverCallback) {
            resized = (width, height) => callback([{ contentRect: { width, height } } as ResizeObserverEntry], this as unknown as ResizeObserver);
          }
          observe(): void {}
          disconnect(): void {}
        },
      );
    });

    afterEach(() => {
      vi.unstubAllGlobals();
      vi.useRealTimers();
    });

    const settle = (show: () => void) => {
      vi.advanceTimersByTime(CARD_HOLD_MS);
      show();
    };

    it('is brought back into view, held, when history is put above it', () => {
      const { conversation, log, show, approve } = render();
      conversation.append(waitingRun(RUN_B, 2, CARD_B));
      show();
      settle(show);
      log.scrollTop = 0;

      conversation.append(answeredRun(RUN_A, 1));
      show();

      expect(log.scrollTop).toBe(HEIGHT);
      expect(approve(CARD_B).disabled).toBe(true);
    });

    it('is brought into view, held, when the hidden log is shown', () => {
      const { conversation, log, show, approve } = render();
      resized(0, 0);
      conversation.append(waitingRun(RUN_A, 1, CARD_A));
      show();
      settle(show);
      log.scrollTop = 0;

      resized(400, 500);
      show();

      expect(log.scrollTop).toBe(HEIGHT);
      expect(approve(CARD_A).disabled).toBe(true);
    });

    it('is brought into view, held, when the window becomes visible', () => {
      const { conversation, log, show, approve } = render();
      conversation.append(waitingRun(RUN_A, 1, CARD_A));
      show();
      settle(show);
      log.scrollTop = 0;

      document.dispatchEvent(new Event('visibilitychange'));
      show();

      expect(log.scrollTop).toBe(HEIGHT);
      expect(approve(CARD_A).disabled).toBe(true);
    });

    it('is held when the log changes its height, and freed again', () => {
      const { conversation, show, approve } = render();
      show();
      resized(400, 500);
      conversation.append(waitingRun(RUN_A, 1, CARD_A));
      show();
      settle(show);

      resized(400, 420);
      show();
      expect(approve(CARD_A).disabled).toBe(true);

      settle(show);
      resized(400, 420);
      show();
      expect(approve(CARD_A).disabled).toBe(false);
      expect(approve(CARD_A).getAttribute('aria-disabled')).toBeNull();
    });

    it('is held when a new width moves the text', () => {
      const { conversation, show, approve } = render();
      show();
      resized(400, 500);
      conversation.append(waitingRun(RUN_A, 1, CARD_A));
      show();
      settle(show);

      resized(300, 500);
      show();

      expect(approve(CARD_A).disabled).toBe(true);
    });
  });
});
