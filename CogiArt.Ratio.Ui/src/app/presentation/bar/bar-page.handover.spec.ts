// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { SessionStateName, SessionStateService } from '@cogiart/common/auth';
import { KC_HANDOVER_ID } from '@cogiart/common/bar';
import { EMPTY_RUN_MEMORY } from '../../domain/constants/memory.constants';
import { ConversationBroadcastChannel } from '../../infrastructure/broadcast/conversation-broadcast.channel';
import { fakeShellBridge, shellBridgeProvider } from '../../testing/fake-shell-bridge.testing';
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
const QUESTION = 'When is my dentist appointment?';

describe('BarPageComponent hand-over (shell contract 2)', () => {
  let bridge: ReturnType<typeof fakeShellBridge>;
  const incoming = new Subject<unknown>();
  const channel = { messages: incoming, post: vi.fn(), receive: (data: unknown) => incoming.next(data) };
  let session: FakeSessionState;
  let fixture: ComponentFixture<BarPageComponent>;
  let element: HTMLElement;
  let http: HttpTestingController;

  function mount(state = 'SignedIn'): void {
    bridge = fakeShellBridge();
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

  function enter(): void {
    field().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
    settle();
  }

  function result(status: 'taken' | 'refused', reason: string | null = null): void {
    bridge.post({ type: 'handover-result', id: ID, status, reason });
  }

  function offer(text: string, mode: 'send' | 'move' = 'move', provenOnThisPc = true, origins: readonly ('Typed' | 'Dictated' | 'Foreign')[] = ['Typed']): void {
    const runs = origins.map((origin, index) => ({ origin, text: index === 0 ? text : ` ${origin}` }));
    bridge.post({ type: 'handover', id: ID, from: 'listen', mode, provenOnThisPc, runs });
    settle();
  }

  function commit(): void {
    bridge.post({ type: 'handover-commit', id: ID });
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
        expect(field().placeholder).toContain('ratio.bar.received');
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
});
