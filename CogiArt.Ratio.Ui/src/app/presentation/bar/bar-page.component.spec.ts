// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SpeechCorrectionOutcome } from '@cogiart/common/speech';
import { EMPTY_RUN_MEMORY } from '../../domain/constants/memory.constants';
import { RequestSegment } from '../../domain/models/runs/request-segment.interface';
import { RunView } from '../../domain/models/runs/run-view.interface';
import { FakeSessionState } from '../../testing/fake-session-state.testing';
import { beforeInput, dropEvent, inputEvent, pasteEvent } from '../../testing/input-events.testing';
import { mountRatioApp } from '../../testing/ratio-app.testing';
import { ratioTestProviders } from '../../testing/ratio-test-providers.testing';
import { composerOf } from '../../testing/request-composer.testing';
import { MainPageComponent } from '../workplace/main/main-page.component';
import { BarPageComponent } from './bar-page.component';

const RUN_ID = '44444444-4444-4444-4444-444444444444';
const RUNS_URL = '/api/runs';
const SPEECH_STATUS_URL = '/api/speech/status';
const SEND_BUTTON = '.kc-bar-send';
const BAR_URL = '/bar';

function answeredRun(): RunView {
  return {
    id: RUN_ID,
    status: 'Answered',
    stopReason: 'None',
    messages: [],
    messageCount: 0,
    pending: [],
    notices: [],
    callNotices: [],
    memory: EMPTY_RUN_MEMORY,
  };
}

describe('BarPageComponent', () => {
  let fixture: ComponentFixture<BarPageComponent>;
  let element: HTMLElement;
  let field: HTMLTextAreaElement;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [BarPageComponent], providers: [...ratioTestProviders(), provideRouter([])] });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(BarPageComponent);
    fixture.detectChanges();
    element = fixture.nativeElement as HTMLElement;
    field = element.querySelector('#ratio-chat-input') as HTMLTextAreaElement;
  });

  afterEach(() => {
    http.match(SPEECH_STATUS_URL);
    http.verify();
  });

  function typeText(text: string): void {
    field.dispatchEvent(beforeInput('insertText', text));
    field.value += text;
    field.dispatchEvent(inputEvent('insertText', text));
  }

  function press(): void {
    fixture.detectChanges();
    const button = element.querySelector(SEND_BUTTON) as HTMLButtonElement;
    expect(button.disabled).toBe(false);
    button.click();
  }

  function sent(): RequestSegment[] {
    press();
    const request = http.expectOne(RUNS_URL);
    expect((request.request.body as { continueRunId: string | null }).continueRunId).toBeNull();
    const segments = (request.request.body as { segments: RequestSegment[] }).segments;
    request.flush(answeredRun());
    return segments;
  }

  describe('page', () => {
    it('shows only the bar: a title for assistive technology and the composer, no conversation, header, navigation or footer', () => {
      expect(element.querySelectorAll('main').length).toBe(1);
      expect(element.querySelector('h1')?.textContent).toContain('ratio.bar.title');
      expect(element.querySelectorAll('ratio-request-composer').length).toBe(1);
      expect(element.querySelector('kc-bar')).not.toBeNull();
      for (const absent of ['header', 'nav', 'footer', '#ratio-chat-log', '#ratio-chat-new', '#ratio-notices', 'ratio-run-memory']) {
        expect(element.querySelector(absent), absent).toBeNull();
      }
      expect(element.querySelector('#ratio-bar-started')).toBeNull();
    });

    it('puts the focus into the field when it opens', () => {
      expect(document.activeElement).toBe(field);
    });

    it('makes the page background transparent while it lives', () => {
      const root = document.documentElement;
      expect(root.classList.contains('ratio-bar-page')).toBe(true);
      fixture.destroy();
      expect(root.classList.contains('ratio-bar-page')).toBe(false);
    });

    it('has its own composer: what the owner writes here never reaches the composer of the main page', () => {
      const main = TestBed.createComponent(MainPageComponent);
      main.detectChanges();
      typeText('Only here');

      expect(composerOf(fixture).draft()).toBe('Only here');
      expect(composerOf(main).draft()).toBe('');
      main.destroy();
    });
  });

  describe('sending', () => {
    it('starts a run with the segments of the composer and no earlier run, and shows the confirmation with the link to the main page', () => {
      typeText('Draft a letter');

      expect(sent()).toEqual([{ kind: 'Speech', text: 'Draft a letter' }]);

      fixture.detectChanges();
      const status = element.querySelector('#ratio-bar-started') as HTMLElement;
      expect(status.getAttribute('role')).toBe('status');
      expect(status.textContent).toContain('ratio.bar.started');
      const link = element.querySelector('#ratio-bar-open') as HTMLAnchorElement;
      expect(link.textContent).toContain('ratio.bar.open-in-ratio');
      expect(link.getAttribute('href')).toBe('/ratio');
    });

    it('clears the composer after the request was accepted, keeps the focus there and does not poll while the voice is off', () => {
      typeText('Draft a letter');
      sent();
      fixture.detectChanges();

      expect(composerOf(fixture).draft()).toBe('');
      expect(composerOf(fixture).segments()).toEqual([]);
      expect(field.value).toBe('');
      expect(document.activeElement).toBe(field);
      http.expectNone((request) => request.url.startsWith(RUNS_URL));
    });

    it('hides the confirmation when the next request goes out', () => {
      typeText('One');
      sent();
      fixture.detectChanges();
      typeText('Two');
      press();
      fixture.detectChanges();

      expect(element.querySelector('#ratio-bar-started')).toBeNull();
      http.expectOne(RUNS_URL).flush(answeredRun());
    });

    it('shows a working indicator and locks the field while the request is on its way', () => {
      typeText('Draft a letter');
      press();
      fixture.detectChanges();

      expect(element.querySelector('#ratio-chat-working')?.textContent).toContain('ratio.chat.working');
      expect(field.disabled).toBe(true);
      http.expectOne(RUNS_URL).flush(answeredRun());
    });

    it.each([
      [409, 'ratio.error.busy'],
      [400, 'ratio.error.message-invalid'],
      [404, 'ratio.error.not-found'],
      [500, 'ratio.error.failed'],
    ])('shows the failure %i inline as an alert, keeps the draft and shows no confirmation', (status, key) => {
      typeText('Draft a letter');
      press();
      http.expectOne(RUNS_URL).flush({}, { status, statusText: 'x' });
      fixture.detectChanges();

      const alert = element.querySelector('#ratio-chat-error') as HTMLElement;
      expect(alert.getAttribute('role')).toBe('alert');
      expect(alert.textContent).toContain(key);
      expect(composerOf(fixture).draft()).toBe('Draft a letter');
      expect(element.querySelector('#ratio-bar-started')).toBeNull();
    });
  });

  describe('Rule 6 contract: the origin reaches RunsService as on the main page', () => {
    it('sends typed text as Speech', () => {
      typeText('Typed words');

      expect(sent()).toEqual([{ kind: 'Speech', text: 'Typed words' }]);
    });

    it('sends pasted text as a Pasted block', () => {
      field.dispatchEvent(pasteEvent('Quarterly figures'));

      expect(sent()).toEqual([{ kind: 'Pasted', text: 'Quarterly figures' }]);
    });

    it('sends dropped text as a Pasted block', () => {
      field.dispatchEvent(dropEvent('Dragged text'));

      expect(sent()).toEqual([{ kind: 'Pasted', text: 'Dragged text' }]);
    });

    it('keeps the order of typed, pasted and typed text: Speech, Pasted, Speech', () => {
      typeText('Summarise this: ');
      field.setSelectionRange(field.value.length, field.value.length);
      field.dispatchEvent(pasteEvent('Quarterly figures'));
      typeText('Thanks');

      expect(sent()).toEqual([
        { kind: 'Speech', text: 'Summarise this: ' },
        { kind: 'Pasted', text: 'Quarterly figures' },
        { kind: 'Speech', text: 'Thanks' },
      ]);
    });

    it('sends a dictation as Speech', () => {
      composerOf(fixture).speech.transcripts.next({ text: 'Please call Anna', beforeCleanup: null, correction: SpeechCorrectionOutcome.SKIPPED });
      TestBed.tick();
      fixture.detectChanges();

      expect(sent()).toEqual([{ kind: 'Speech', text: 'Please call Anna' }]);
    });

    it('sends text set without any event, as a programmatic prefill, as Pasted and never as Speech', () => {
      composerOf(fixture).draft.set('Prefilled');

      expect(sent()).toEqual([{ kind: 'Pasted', text: 'Prefilled' }]);
    });
  });
});

describe('the /bar route', () => {
  afterEach(() => {
    TestBed.inject(HttpTestingController).match(SPEECH_STATUS_URL);
  });

  it('opens outside the shell for a signed-in owner and keeps the toast host', async () => {
    const { element, router } = await mountRatioApp(new FakeSessionState('SignedIn'), BAR_URL);

    expect(router.url).toBe(BAR_URL);
    expect(element.querySelector('ratio-bar-page')).not.toBeNull();
    expect(element.querySelector('ratio-shell')).toBeNull();
    expect(element.querySelector('ratio-toast-host')).not.toBeNull();
  });

  it('sends a signed-out owner to the sign-in page and brings the owner back to /bar', async () => {
    const { router } = await mountRatioApp(new FakeSessionState('SignedOut'), BAR_URL);

    expect(router.url).toBe('/login?returnUrl=%2Fbar');
  });
});
