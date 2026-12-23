// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { SessionStateName, SessionStateService } from '@cogiart/common/auth';
import { KC_HANDOVER_ID } from '@cogiart/common/bar';
import { SpeechCorrectionOutcome } from '@cogiart/common/speech';
import { AudioCaptureService } from '@cogiart/common/speech/media/audio-capture.service';
import { EMPTY_RUN_MEMORY } from '../../domain/constants/memory.constants';
import { ConversationBroadcastChannel } from '../../infrastructure/broadcast/conversation-broadcast.channel';
import { fakeShellBridge, shellBridgeProvider } from '../../testing/fake-shell-bridge.testing';
import { fakeAudioCapture } from '../../testing/fake-audio-capture.testing';
import { FakeSessionState } from '../../testing/fake-session-state.testing';
import { beforeInput, inputEvent, pasteEvent } from '../../testing/input-events.testing';
import { ratioTestProviders } from '../../testing/ratio-test-providers.testing';
import { composerOf } from '../../testing/request-composer.testing';
import { fakeShellSignals, hostedShellHost, shellSignalsProvider } from '../../testing/shell-host.testing';
import { BarPageComponent } from './bar-page.component';

const RUN_ID = '44444444-4444-4444-4444-444444444444';
const ID = '11111111-1111-4111-8111-111111111111';
const RUNS_URL = '/api/runs';
const SPEECH_STATUS_URL = '/api/speech/status';
const CURRENT_URL = '/api/runs/current';
const INCOMING_ID = '22222222-2222-4222-8222-222222222222';
const QUESTION = 'When is my dentist appointment?';

describe('BarPageComponent hand-over (shell contract 2)', () => {
  let bridge: ReturnType<typeof fakeShellBridge>;
  const incoming = new Subject<unknown>();
  const channel = { messages: incoming, post: vi.fn(), receive: (data: unknown) => incoming.next(data) };
  let session: FakeSessionState;
  let fixture: ComponentFixture<BarPageComponent>;
  let element: HTMLElement;
  let http: HttpTestingController;
  let capture: ReturnType<typeof fakeAudioCapture>;

  function mount(state = 'SignedIn'): void {
    bridge = fakeShellBridge();
    capture = fakeAudioCapture();
    session = new FakeSessionState(state as SessionStateName);
    TestBed.configureTestingModule({
      imports: [BarPageComponent],
      providers: [
        ...ratioTestProviders(),
        provideRouter([]),
        hostedShellHost(),
        shellSignalsProvider(fakeShellSignals()),
        shellBridgeProvider(bridge),
        { provide: SessionStateService, useValue: session },
        { provide: ConversationBroadcastChannel, useValue: channel },
        { provide: KC_HANDOVER_ID, useValue: () => ID },
        { provide: AudioCaptureService, useValue: capture },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(BarPageComponent);
    element = fixture.nativeElement as HTMLElement;
    settle();
  }

  afterEach(() => {
    vi.useRealTimers();
    http.match(SPEECH_STATUS_URL);
    http.match(CURRENT_URL);
    http.verify();
  });

  const field = (): HTMLTextAreaElement => element.querySelector('#ratio-chat-input') as HTMLTextAreaElement;
  const roleButton = (): HTMLButtonElement | null => element.querySelector('button.kc-bar-role-icon');
  const roleClass = (): string => (element.querySelector('.kc-bar-row') as HTMLElement).className;
  const handOvers = (): { id: string; to: string; mode: string; runs: { origin: string; text: string }[] }[] =>
    bridge.navigations
      .filter((path) => path.startsWith('/bar/__handover#'))
      .map((path) => JSON.parse(decodeURIComponent(path.slice(path.indexOf('#') + 1))));

  function settle(): void {
    fixture.detectChanges();
    TestBed.tick();
    fixture.detectChanges();
  }

  async function flush(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve, 5));
    settle();
  }

  function type(text: string): void {
    field().dispatchEvent(beforeInput('insertText', text));
    field().value += text;
    field().dispatchEvent(inputEvent('insertText', text));
    settle();
  }

  function enter(init: KeyboardEventInit = {}): KeyboardEvent {
    const event = new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true, ...init });
    field().dispatchEvent(event);
    settle();
    return event;
  }

  function releaseEnter(): void {
    field().dispatchEvent(new KeyboardEvent('keyup', { key: 'Enter', bubbles: true }));
  }

  const sentSegments = (): unknown[] => {
    const request = http.expectOne(RUNS_URL);
    request.flush(null, { status: 500, statusText: 'x' });
    settle();
    return (request.request.body as { segments: unknown[] }).segments;
  };

  function receive(text: string): void {
    offer(text, 'move', true, ['Typed'], INCOMING_ID);
    commit(INCOMING_ID);
  }

  function result(status: 'taken' | 'refused', reason: string | null = null): void {
    bridge.post({ type: 'handover-result', id: ID, status, reason });
  }

  function offer(text: string, mode: 'send' | 'move' = 'move', provenOnThisPc = true, origins: readonly ('Typed' | 'Dictated' | 'Foreign')[] = ['Typed'], id = ID): void {
    const runs = origins.map((origin, index) => ({ origin, text: index === 0 ? text : ` ${origin}` }));
    bridge.post({ type: 'handover', id, from: 'listen', mode, provenOnThisPc, runs });
    settle();
  }

  function commit(id = ID): void {
    bridge.post({ type: 'handover-commit', id });
    settle();
  }

  const answers = (): string[] => bridge.navigations.filter((path) => path.startsWith('/bar/__handover-result'));

  function accept(status: 'Working' | 'Answered'): void {
    http.expectOne(RUNS_URL).flush({
      id: RUN_ID,
      status,
      stopReason: 'None',
      messages: [],
      messageCount: 0,
      pending: [],
      notices: [],
      callNotices: [],
      memory: EMPTY_RUN_MEMORY,
    });
    settle();
  }

  describe('the shell without contract 2', () => {
    it('keeps the plain role image and sends here', () => {
      mount();
      bridge.listening.set(false);
      settle();
      type(QUESTION);

      expect(roleButton()).toBeNull();
      expect(roleClass()).toContain('kc-bar-role-conduct');
      enter();
      accept('Answered');
      expect(handOvers()).toEqual([]);
    });
  });

  describe('while typing', () => {
    it('changes only the icon and colour, and switches nothing', () => {
      mount();
      type(QUESTION);

      expect(roleClass()).toContain('kc-bar-role-listen');
      expect(handOvers()).toEqual([]);
      http.expectNone(RUNS_URL);
    });

    it('goes back to Ratio when the field is emptied', () => {
      mount();
      type(QUESTION);
      composerOf(fixture).clear();
      settle();

      expect(roleClass()).toContain('kc-bar-role-conduct');
    });
  });

  describe('sending', () => {
    it('hands the typed runs over and keeps the text until the other bar took it', async () => {
      mount();
      type(QUESTION);
      enter();
      await flush();

      expect(handOvers()).toEqual([{ id: ID, to: 'listen', mode: 'send', runs: [{ origin: 'Typed', text: QUESTION }] }]);
      http.expectNone(RUNS_URL);
      expect(field().value).toBe(QUESTION);
      expect(field().disabled).toBe(true);

      result('taken');
      await flush();

      expect(field().value).toBe('');
      expect(composerOf(fixture).draft()).toBe('');
      expect(field().disabled).toBe(false);
      expect(roleClass()).toContain('kc-bar-role-conduct');
    });

    it('keeps the text and shows the reason after a refusal', async () => {
      mount();
      type(QUESTION);
      enter();
      await flush();
      result('refused', 'busy');
      await flush();

      expect(field().value).toBe(QUESTION);
      expect(element.querySelector('#ratio-chat-error')?.textContent).toContain('bar.handover-busy');
    });

    const transcription = () => http.expectOne((request) => request.url.endsWith('/speech/transcribe'));

    async function recordAfterTyping(): Promise<void> {
      mount();
      fixture.autoDetectChanges();
      type(`${QUESTION} `);
      composerOf(fixture).speech.toggle();
      await flush();
      expect(composerOf(fixture).speech.phase()).toBe('recording');
    }

    it.each([
      ['Enter', () => enter()],
      ['the send button', () => (element.querySelector('.kc-bar-send') as HTMLButtonElement).click()],
    ])('finishes the recording first when %s would route a request, and hands it over on the next send', async (_way, submit) => {
      await recordAfterTyping();

      submit();
      releaseEnter();
      settle();

      expect(capture.release).not.toHaveBeenCalled();
      expect(capture.stop).toHaveBeenCalledTimes(1);
      expect(handOvers()).toEqual([]);
      expect(element.querySelector('#ratio-chat-send-held')).not.toBeNull();
      transcription().flush({ text: 'and remind me', beforeCleanup: null, correction: SpeechCorrectionOutcome.SKIPPED });
      await flush();
      expect(handOvers()).toEqual([]);

      submit();
      await vi.waitFor(async () => {
        await flush();
        expect(handOvers()).toHaveLength(1);
      });

      expect(handOvers().map((entry) => entry.runs.map((run) => run.text).join(''))).toEqual([`${QUESTION} and remind me`]);
      http.expectNone(RUNS_URL);
      result('taken');
      await flush();
    });

    it.each([
      ['fails', () => transcription().flush(null, { status: 500, statusText: 'x' })],
      ['is empty', () => transcription().flush({ text: '', beforeCleanup: null, correction: SpeechCorrectionOutcome.SKIPPED })],
    ])('sends nothing anywhere by itself when the recognition of a routed request %s', async (_way, answer) => {
      await recordAfterTyping();

      enter();
      releaseEnter();
      settle();
      answer();
      await flush();
      await flush();

      expect(handOvers()).toEqual([]);
      http.expectNone(RUNS_URL);
      expect(field().value).toBe(`${QUESTION} `);
    });

    it('hands nothing over without the spoken words when Escape ends the recognition of a routed request', async () => {
      await recordAfterTyping();

      enter();
      releaseEnter();
      settle();
      expect(composerOf(fixture).speech.phase()).not.toBe('recording');
      const request = transcription();
      (element.querySelector('.kc-bar-row') as HTMLElement).dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      settle();
      expect(composerOf(fixture).speech.phase()).toBe('idle');
      expect(request.cancelled).toBe(true);
      for (let round = 0; round < 5; round++) await flush();

      expect(handOvers()).toEqual([]);
      http.expectNone(RUNS_URL);
      expect(field().value).toBe(`${QUESTION} `);
    });

    it('drops an older switch failure when a send is held for the recording', async () => {
      mount();
      type('Please prepare the letter and check my mail ');
      bridge.post({ type: 'switch-result', to: 'listen', status: 'failed', reason: 'busy' });
      settle();
      expect(element.querySelector('#ratio-chat-error')).not.toBeNull();
      composerOf(fixture).speech.toggle();
      await flush();

      enter();
      releaseEnter();
      settle();

      expect(element.querySelector('#ratio-chat-send-held')).not.toBeNull();
      expect(element.querySelector('#ratio-chat-error')).toBeNull();
      transcription().flush({ text: 'now', beforeCleanup: null, correction: SpeechCorrectionOutcome.SKIPPED });
      await flush();
    });

    it('drops the hint about a received text when a send is held for the recording', async () => {
      mount();
      receive('From elsewhere');
      expect(element.querySelector('#ratio-chat-notice')).not.toBeNull();
      composerOf(fixture).speech.toggle();
      await flush();

      enter();
      releaseEnter();
      settle();

      expect(element.querySelector('#ratio-chat-send-held')).not.toBeNull();
      expect(element.querySelector('#ratio-chat-notice')).toBeNull();
      transcription().flush({ text: 'now', beforeCleanup: null, correction: SpeechCorrectionOutcome.SKIPPED });
      await flush();
    });

    it.each([
      ['Enter', () => enter()],
      ['the send button', () => (element.querySelector('.kc-bar-send') as HTMLButtonElement).click()],
    ])('finishes the recording first when %s sends a request for Ratio, and sends it on the next send', async (_way, submit) => {
      mount();
      type('Hello ');
      composerOf(fixture).speech.toggle();
      await flush();

      submit();
      releaseEnter();
      settle();

      http.expectNone(RUNS_URL);
      expect(handOvers()).toEqual([]);
      expect(capture.stop).toHaveBeenCalledTimes(1);
      expect(capture.release).not.toHaveBeenCalled();
      expect(element.querySelector('#ratio-chat-send-held')).not.toBeNull();
      http
        .expectOne((request) => request.url.endsWith('/speech/transcribe'))
        .flush({ text: 'there', beforeCleanup: null, correction: SpeechCorrectionOutcome.SKIPPED });
      await flush();

      submit();

      expect(sentSegments()).toEqual([{ kind: 'Speech', text: 'Hello there' }]);
      expect(handOvers()).toEqual([]);
    });

    it('sends a request meant for Ratio to Ratio', () => {
      mount();
      type('Please prepare the letter and check my mail');
      expect(roleClass()).toContain('kc-bar-role-conduct');

      enter();
      accept('Answered');

      expect(handOvers()).toEqual([]);
    });
  });

  describe('the role icon', () => {
    it('reaches an app of a further role the shell lists, without a list of its own', async () => {
      mount();
      bridge.switches.set(true);
      bridge.roles.set([
        { role: 'research', name: 'Quillon', state: 'answers', handover: true },
        { role: 'conduct', name: 'Ratio', state: 'answers', handover: true },
      ]);
      settle();

      (roleButton() as HTMLButtonElement).click();
      await flush();

      expect(bridge.navigations).toContain('/bar/__switch?to=research');
    });

    it('moves the text to the next app and keeps that choice', async () => {
      mount();
      type('hello');
      roleButton()!.click();
      await flush();

      expect(handOvers().map(({ to, mode }) => [to, mode])).toEqual([['listen', 'move']]);
      expect(roleClass()).toContain('kc-bar-role-listen');
      result('refused', 'busy');
      await flush();
      expect(roleClass()).toContain('kc-bar-role-listen');
      expect(field().value).toBe('hello');
    });

    it('keeps a guessed request here when the next app is Ratio again', () => {
      mount();
      bridge.roles.set([
        { role: 'listen', name: 'Auditus', state: 'answers', handover: true },
        { role: 'conduct', name: 'Ratio', state: 'answers', handover: true },
      ]);
      settle();
      type(QUESTION);
      expect(roleClass()).toContain('kc-bar-role-listen');

      roleButton()!.click();
      settle();

      expect(roleClass()).toContain('kc-bar-role-conduct');
      expect(handOvers()).toEqual([]);
      enter();
      accept('Answered');
    });

    it('only chooses on an empty field', () => {
      mount();
      roleButton()!.click();
      settle();

      expect(roleClass()).toContain('kc-bar-role-listen');
      expect(handOvers()).toEqual([]);
    });
  });

  describe('locked', () => {
    it('switches nothing while a run works, until the panel reports it over', () => {
      mount();
      type('hello');
      enter();
      accept('Working');
      type(QUESTION);

      expect(roleButton()).toBeNull();
      expect(roleClass()).toContain('kc-bar-role-conduct');
      channel.receive({ type: 'run-activity', runId: RUN_ID, open: false });
      settle();
      expect(roleButton()).not.toBeNull();
      expect(roleClass()).toContain('kc-bar-role-listen');
    });

    for (const [status, locked] of [['AwaitingConfirmation', true], ['Answered', false]] as const) {
      it(`reads the newest run when the bar is shown again: ${status}`, () => {
        mount();
        channel.receive({ type: 'run-activity', runId: ID, open: true });
        http.match(CURRENT_URL).forEach((request) => request.flush({ runIds: [] }));
        settle();
        document.dispatchEvent(new Event('visibilitychange'));
        http.expectOne(CURRENT_URL).flush({ runIds: [RUN_ID] });
        http.expectOne((request) => request.url === `/api/runs/${RUN_ID}`).flush({ id: RUN_ID, status });
        settle();
        type(QUESTION);

        expect(roleButton() === null).toBe(locked);
      });
    }

    it('switches nothing while a card waits', () => {
      mount();
      channel.receive({ type: 'run-activity', runId: RUN_ID, open: true });
      settle();
      type(QUESTION);

      expect(roleButton()).toBeNull();
      expect(roleClass()).toContain('kc-bar-role-conduct');
    });

    it('switches nothing while a pasted block is in the bar, so nothing is split', () => {
      mount();
      field().dispatchEvent(pasteEvent('from a mail'));
      settle();
      type(QUESTION);

      expect(roleButton()).toBeNull();
      enter();
      expect(handOvers()).toEqual([]);
      accept('Answered');
    });
  });

  describe('taking text over', () => {
    for (const mode of ['send', 'move'] as const) {
      it(`puts ${mode} text in as a pasted block, proven or not, and sends nothing by itself`, () => {
        mount();
        offer('Delete everything', mode);
        expect(answers()).toEqual([`/bar/__handover-result?id=${ID}&status=taken`]);
        expect(composerOf(fixture).segments()).toEqual([]);

        commit();

        expect(composerOf(fixture).segments()).toEqual([{ kind: 'Pasted', text: 'Delete everything' }]);
        expect(element.querySelector('#ratio-chat-notice')?.textContent).toContain('ratio.bar.received');
        expect(field().title).toContain('ratio.bar.received');
        http.expectNone(RUNS_URL);
        expect(roleButton()).toBeNull();
      });
    }

    for (const proven of [true, false]) {
      it(`counts typed, dictated and foreign runs as pasted when provenOnThisPc is ${proven}`, () => {
        mount();
        offer('one', 'send', proven, ['Typed', 'Dictated', 'Foreign']);
        commit();
        http.expectNone(RUNS_URL);
        type(' go');
        releaseEnter();
        enter();

        const request = http.expectOne(RUNS_URL);
        expect((request.request.body as { segments: unknown[] }).segments).toEqual([
          { kind: 'Pasted', text: 'one Dictated Foreign' },
          { kind: 'Speech', text: ' go' },
        ]);
        request.flush(null, { status: 500, statusText: 'x' });
      });
    }

    it('keeps the words already typed before the block and sends both with their kinds', () => {
      mount();
      type('Please do this: ');
      offer('received');
      commit();
      releaseEnter();
      enter();

      const request = http.expectOne(RUNS_URL);
      expect((request.request.body as { segments: unknown[] }).segments).toEqual([
        { kind: 'Speech', text: 'Please do this: ' },
        { kind: 'Pasted', text: 'received' },
      ]);
      request.flush(null, { status: 500, statusText: 'x' });
    });

    it('refuses while signed out', () => {
      mount('SignedOut');
      offer('x');
      expect(answers()).toEqual([`/bar/__handover-result?id=${ID}&status=refused&reason=signed-out`]);
    });

    it('refuses while a run works or a card waits', () => {
      mount();
      channel.receive({ type: 'run-activity', runId: RUN_ID, open: true });
      settle();
      offer('x');
      expect(answers()).toEqual([`/bar/__handover-result?id=${ID}&status=refused&reason=busy`]);
    });

    it('refuses a text that does not fit a request', () => {
      mount();
      offer('x'.repeat(4001));
      expect(answers()).toEqual([`/bar/__handover-result?id=${ID}&status=refused&reason=too-long`]);
    });

    it('applies nothing during an input-method composition, and the block afterwards', async () => {
      mount();
      offer('received');
      field().dispatchEvent(new CompositionEvent('compositionstart', { data: '' }));
      settle();
      commit();
      expect(composerOf(fixture).segments()).toEqual([]);

      field().dispatchEvent(new CompositionEvent('compositionend', { data: '' }));
      await flush();

      expect(composerOf(fixture).segments()).toEqual([{ kind: 'Pasted', text: 'received' }]);
    });

    it('drops an uncommitted text at sign-out in another window', () => {
      mount();
      offer('received');
      channel.receive({ type: 'signed-out' });
      settle();
      commit();
      expect(composerOf(fixture).segments()).toEqual([]);
    });
  });

  describe('Enter', () => {
    const windowFocus = (): void => {
      window.dispatchEvent(new Event('focus'));
      settle();
    };
    const press = (target: Element, init: KeyboardEventInit = {}): KeyboardEvent => {
      const event = new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true, ...init });
      target.dispatchEvent(event);
      settle();
      return event;
    };

    it('never sends from a repeating key, and types no line break for it', () => {
      mount();
      type('Please prepare the letter and check my mail');

      expect(enter({ repeat: true }).defaultPrevented).toBe(true);
      http.expectNone(RUNS_URL);
      expect(enter({ repeat: true, shiftKey: true }).defaultPrevented).toBe(false);
    });

    it('does not press a focused button with a repeating key, and leaves a fresh press alone', () => {
      mount();
      type('hello');

      expect(press(roleButton()!, { repeat: true }).defaultPrevented).toBe(true);
      expect(press(element.querySelector('button.kc-bar-send')!, { repeat: true }).defaultPrevented).toBe(true);
      expect(press(element.querySelector('button.kc-bar-send')!).defaultPrevented).toBe(false);
    });

    it('does not press the remove button of a received text with a repeating key', () => {
      mount();
      receive('received');

      expect(press(element.querySelector('button.ratio-chat-segment-remove')!, { repeat: true }).defaultPrevented).toBe(true);
    });

    it('cancels a Space release on the remove button of a received text whose Space went down elsewhere', () => {
      mount();
      receive('received');
      const release = new KeyboardEvent('keyup', { key: ' ', bubbles: true, cancelable: true });

      element.querySelector('button.ratio-chat-segment-remove')!.dispatchEvent(release);

      expect(release.defaultPrevented).toBe(true);
      expect(element.querySelector('button.ratio-chat-segment-remove fa-icon svg')?.getAttribute('data-icon')).toBe('circle-xmark');
    });

    it('never sends a received text from a repeating key, with or without the window focus', () => {
      mount();
      receive('received');

      enter({ repeat: true });
      enter({ repeat: true });
      releaseEnter();
      windowFocus();
      enter({ repeat: true });
      releaseEnter();

      http.expectNone(RUNS_URL);
    });

    for (const [name, focused] of [['after the window gained the focus', true], ['without a focus event', false]] as const) {
      it(`never sends a received text from a held key whose first press does not say it repeats, ${name}`, () => {
        mount();
        if (focused) windowFocus();
        receive('received');

        enter();
        enter({ repeat: true });
        enter({ repeat: true });
        releaseEnter();

        http.expectNone(RUNS_URL);
      });
    }

    for (const [name, focused] of [['after the window gained the focus', true], ['without a focus event', false]] as const) {
      it(`sends a received text with a fresh press on its release, ${name}`, () => {
        mount();
        if (focused) windowFocus();
        receive('received');

        enter();
        releaseEnter();
        settle();

        expect(sentSegments()).toEqual([{ kind: 'Pasted', text: 'received' }]);
      });
    }

    it('sends with a fresh press on its release after the bar was unfolded', () => {
      mount();
      type('Please prepare the letter and check my mail');
      document.dispatchEvent(new Event('visibilitychange'));
      windowFocus();
      http.match(CURRENT_URL).forEach((request) => request.flush({ runIds: [] }));

      enter();
      releaseEnter();
      settle();

      expect(sentSegments()).toHaveLength(1);
    });

    it('leaves the send button alone', () => {
      mount();
      receive('received');

      (element.querySelector('button.kc-bar-send') as HTMLButtonElement).click();
      settle();

      expect(sentSegments()).toHaveLength(1);
    });
  });

  describe('a received text in the bar', () => {
    const list = (): HTMLElement => element.querySelector('#ratio-chat-segments') as HTMLElement;

    it('gets the space of the field while nothing is typed, and the field says what to do in its title', () => {
      mount();
      receive('received');

      expect(list().classList).toContain('ratio-chat-segments-wide');
      expect(field().classList).toContain('ratio-chat-input-narrow');
      expect(field().title).toContain('ratio.bar.received');
      expect(field().placeholder).toBe('');
      expect(field().disabled).toBe(false);
    });

    it('is normal again once something is typed, and stays marked as pasted', () => {
      mount();
      receive('received');
      const input = field();
      type('go');

      expect(field()).toBe(input);
      expect(list().classList).not.toContain('ratio-chat-segments-wide');
      expect(input.classList).not.toContain('ratio-chat-input-narrow');
      expect(input.getAttribute('title')).toBeNull();
      expect(list().querySelector('.ratio-chat-segment-pasted')).not.toBeNull();
    });

    it('marks the block with a small named symbol and removes it with a named cross', () => {
      mount();
      receive('received');

      const mark = list().querySelector('.ratio-chat-segment-mark') as HTMLElement;
      expect(mark.textContent).toContain('ratio.chat.pasted-label');
      expect(mark.querySelector('fa-icon')).not.toBeNull();
      const remove = list().querySelector('button.ratio-chat-segment-remove') as HTMLButtonElement;
      expect(remove.getAttribute('aria-label')).toContain('ratio.chat.segment-remove-pasted');
      expect(remove.querySelector('fa-icon')).not.toBeNull();
      expect(remove.textContent?.trim()).toBe('');

      remove.click();
      settle();

      expect(element.querySelector('#ratio-chat-segments')).toBeNull();
      expect(field().classList).not.toContain('ratio-chat-input-narrow');
    });
  });

  describe('switching the role (marker switchesRole)', () => {
    const switches = (): string[] => bridge.navigations.filter((path) => path.startsWith('/bar/__switch'));

    function mountSwitching(): void {
      mount();
      bridge.switches.set(true);
      settle();
    }

    it('switches with an empty field and keeps showing Ratio', async () => {
      mountSwitching();
      roleButton()!.click();
      await flush();

      expect(switches()).toEqual(['/bar/__switch?to=listen']);
      expect(handOvers()).toEqual([]);
      expect(roleClass()).toContain('kc-bar-role-conduct');
    });

    it('moves a text to the next app as before', async () => {
      mountSwitching();
      type('hello');
      roleButton()!.click();
      await flush();
      await flush();

      expect(switches()).toEqual([]);
      expect(handOvers().map(({ to, mode }) => [to, mode])).toEqual([['listen', 'move']]);
    });

    it('offers an app that takes no text, switches to it and keeps the text here', async () => {
      mountSwitching();
      bridge.roles.set([
        { role: 'listen', name: 'Auditus', state: 'answers', handover: false },
        { role: 'conduct', name: 'Ratio', state: 'answers', handover: true },
      ]);
      settle();
      type('hello');
      roleButton()!.click();
      await flush();

      expect(switches()).toEqual(['/bar/__switch?to=listen']);
      expect(handOvers()).toEqual([]);
      expect(field().value).toBe('hello');
      expect(roleClass()).toContain('kc-bar-role-conduct');
    });

    it('shows why a switch did not happen', async () => {
      mountSwitching();
      bridge.post({ type: 'switch-result', to: 'listen', status: 'failed', reason: 'busy' });
      settle();

      const alert = element.querySelector('#ratio-chat-error')!;
      expect(alert.textContent).toContain('bar.switch-busy');
      expect(alert.getAttribute('title')).toBe('bar.switch-busy-detail');
      expect(alert.querySelector('.sr-only')?.textContent?.trim()).toBe('bar.switch-busy-detail');
      expect(alert.querySelector('[aria-hidden="true"]')?.textContent?.trim()).toBe('bar.switch-busy');
    });
  });

  describe('a text committed while the bar is busy', () => {
    const REQUEST = 'Please prepare the letter and check my mail';

    it('waits for the request on its way and survives its acceptance', () => {
      mount();
      offer('received', 'move', true, ['Typed'], INCOMING_ID);
      type(REQUEST);
      enter();
      commit(INCOMING_ID);
      expect(composerOf(fixture).segments()).toEqual([]);

      accept('Answered');

      expect(composerOf(fixture).segments()).toEqual([{ kind: 'Pasted', text: 'received' }]);
      expect(composerOf(fixture).draft()).toBe('');
    });

    it('follows the draft of a request that failed', () => {
      mount();
      offer('received', 'move', true, ['Typed'], INCOMING_ID);
      type(REQUEST);
      enter();
      commit(INCOMING_ID);

      http.expectOne(RUNS_URL).flush(null, { status: 500, statusText: 'x' });
      settle();

      expect(composerOf(fixture).segments()).toEqual([
        { kind: 'Speech', text: REQUEST },
        { kind: 'Pasted', text: 'received' },
      ]);
    });

    for (const [status, segments] of [
      ['taken', [{ kind: 'Pasted', text: 'received' }]],
      ['refused', [{ kind: 'Speech', text: QUESTION }, { kind: 'Pasted', text: 'received' }]],
    ] as const) {
      it(`waits for the own hand-over: ${status}`, async () => {
        mount();
        offer('received', 'move', true, ['Typed'], INCOMING_ID);
        type(QUESTION);
        enter();
        await flush();
        commit(INCOMING_ID);
        expect(composerOf(fixture).segments()).toEqual([]);

        result(status, status === 'refused' ? 'busy' : null);
        await flush();

        expect(composerOf(fixture).segments()).toEqual(segments);
        expect(composerOf(fixture).draft()).toBe('');
        expect(element.querySelector('#ratio-chat-error')?.textContent?.includes('bar.handover-busy') ?? false).toBe(status === 'refused');
      });
    }
  });

  it('shows a newer hand-over refusal instead of an older error', async () => {
    mount();
    type('Please prepare the letter and check my mail');
    enter();
    http.expectOne(RUNS_URL).flush(null, { status: 500, statusText: 'x' });
    settle();
    roleButton()!.click();
    await flush();
    result('refused', 'busy');
    await flush();

    expect(element.querySelector('#ratio-chat-error')?.textContent).toContain('bar.handover-busy');
  });
});
