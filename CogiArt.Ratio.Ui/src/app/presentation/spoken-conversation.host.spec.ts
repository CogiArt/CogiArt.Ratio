// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the two pages with the composer give the spoken conversation: the main page in a plain browser and the input bar inside the
 * client shell, driven through their ConversationHost without a microphone.
 */
import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import { KcBarOrigin } from '@cogiart/common/bar';
import { ConversationHost, ConversationTurn } from '@cogiart/common/speech';
import { POLL_INTERVAL_MS } from '../domain/constants/run.constants';
import { conversationChannelProvider, fakeConversationChannel } from '../testing/conversation-channel.testing';
import { FakeSessionState } from '../testing/fake-session-state.testing';
import { fakeSpeechOutput, speechOutputProvider } from '../testing/fake-speech-output.testing';
import { beforeInput, inputEvent } from '../testing/input-events.testing';
import { mountRatioApp } from '../testing/ratio-app.testing';
import { ratioTestProviders } from '../testing/ratio-test-providers.testing';
import { composerOf } from '../testing/request-composer.testing';
import { answeredRun, RUN_A, RUN_B, waitingRun, workingRun } from '../testing/run-fixtures.testing';
import { fakeShellSignals, hostedShellHost, shellSignalsProvider } from '../testing/shell-host.testing';
import { BarPageComponent } from './bar/bar-page.component';
import { MainPageComponent } from './workplace/main/main-page.component';

const RUNS = '/api/runs';
const HEARD: ConversationTurn = { text: 'Was steht heute an?', origin: KcBarOrigin.HEARD, language: 'de' };
const HEARD_BODY = [{ kind: 'Heard', text: HEARD.text }];
const conversationPoll = `${RUNS}/${RUN_A}?after=1`;
const fullRead = `${RUNS}/${RUN_A}?after=0`;

const field = (element: HTMLElement): HTMLTextAreaElement => element.querySelector<HTMLTextAreaElement>('#ratio-chat-input')!;

const type = (element: HTMLElement, text: string): void => {
  const input = field(element);
  input.dispatchEvent(beforeInput('insertText', text));
  input.value = text;
  input.dispatchEvent(inputEvent('insertText', text));
};

describe('the main page as host of the spoken conversation', () => {
  let fixture: ComponentFixture<MainPageComponent>;
  let http: HttpTestingController;
  let output: ReturnType<typeof fakeSpeechOutput>;
  let host: ConversationHost;

  const setup = (voice = true): void => {
    output = fakeSpeechOutput(voice);
    TestBed.configureTestingModule({
      imports: [MainPageComponent],
      providers: [...ratioTestProviders(), provideRouter([]), speechOutputProvider(output), conversationChannelProvider(fakeConversationChannel())],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(MainPageComponent);
    refresh();
    host = fixture.componentInstance.conversationHost;
  };
  const refresh = (): void => {
    TestBed.tick();
    fixture.detectChanges();
  };
  const step = async (): Promise<void> => {
    await vi.advanceTimersByTimeAsync(POLL_INTERVAL_MS);
    refresh();
  };

  beforeEach(() => vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'] }));
  afterEach(() => vi.useRealTimers());

  it('sends one heard segment alone and leaves the draft where it is', () => {
    setup();
    type(fixture.nativeElement as HTMLElement, 'half a sentence');
    refresh();

    expect(host.send(HEARD)).toBe(true);
    expect(host.busy()).toBe(true);
    const request = http.expectOne(RUNS);
    expect(request.request.body.segments).toEqual(HEARD_BODY);
    request.flush(workingRun(RUN_A, 1));
    refresh();

    expect(composerOf(fixture).draft()).toBe('half a sentence');
  });

  it('stays busy until the answer was handed to the voice, although the page saw it first', async () => {
    setup();
    host.send(HEARD);
    http.expectOne(RUNS).flush(workingRun(RUN_A, 1));
    refresh();
    await step();
    const page = http.expectOne(conversationPoll);
    const voice = http.expectOne(fullRead);
    page.flush(answeredRun(RUN_A, 1));
    refresh();

    expect(host.busy()).toBe(true);
    expect(output.said()).toEqual([]);

    voice.flush(answeredRun(RUN_A, 1, 'Nichts.'));
    refresh();

    expect(output.said()).toEqual(['Nichts.']);
    expect(host.busy()).toBe(false);
  });

  it('is busy until the run ended when nothing is spoken', async () => {
    setup(false);
    host.send(HEARD);
    http.expectOne(RUNS).flush(workingRun(RUN_A, 1));
    refresh();
    expect(host.busy()).toBe(true);
    await step();
    http.expectOne(conversationPoll).flush(answeredRun(RUN_A, 1));
    refresh();

    expect(host.busy()).toBe(false);
  });

  it('refuses a heard sentence while a run works and while a card waits, and is not busy at the card', async () => {
    setup();
    host.send(HEARD);
    http.expectOne(RUNS).flush(workingRun(RUN_A, 1));
    refresh();
    expect(host.send(HEARD)).toBe(false);
    await step();
    http.expectOne(conversationPoll).flush(waitingRun(RUN_A, 1));
    http.expectOne(fullRead).flush(waitingRun(RUN_A, 1));
    refresh();

    expect(host.cardOpen()).toBe(true);
    expect(host.busy()).toBe(false);
    expect(host.send(HEARD)).toBe(false);
    http.expectNone(RUNS);
  });

  it('is free again when the request is refused', () => {
    setup();
    host.send(HEARD);
    http.expectOne(RUNS).flush(null, { status: 500, statusText: 'Error' });
    refresh();

    expect(host.busy()).toBe(false);
  });

  it('cancels the running answer by the cancel route', () => {
    setup();
    host.send(HEARD);
    http.expectOne(RUNS).flush(workingRun(RUN_A, 1));
    refresh();

    host.stopRun();

    http.expectOne(`${RUNS}/${RUN_A}/cancel`);
  });

  it('leaves a waiting card alone when the mode stops an answer', async () => {
    setup();
    host.send(HEARD);
    http.expectOne(RUNS).flush(workingRun(RUN_A, 1));
    refresh();
    await step();
    http.expectOne(conversationPoll).flush(waitingRun(RUN_A, 1));
    http.expectOne(fullRead).flush(waitingRun(RUN_A, 1));
    refresh();

    host.stopRun();

    http.expectNone(`${RUNS}/${RUN_A}/cancel`);
  });

  it('cancels a typed request that was stopped while it was still on its way', async () => {
    setup();
    fixture.componentInstance.send([{ kind: 'Speech', text: 'typed' }]);
    host.stopRun();
    http.expectOne(RUNS).flush(workingRun(RUN_A, 1));
    await vi.advanceTimersByTimeAsync(0);
    refresh();

    http.expectOne(`${RUNS}/${RUN_A}/cancel`);
  });

  it('cancels a run that was stopped while its request was still on its way', async () => {
    setup();
    host.send(HEARD);
    host.stopRun();
    http.expectOne(RUNS).flush(workingRun(RUN_A, 1));
    await vi.advanceTimersByTimeAsync(0);
    refresh();

    http.expectOne(`${RUNS}/${RUN_A}/cancel`);
  });
});

describe('the input bar as host of the spoken conversation', () => {
  let http: HttpTestingController;
  let bar: BarPageComponent;
  let element: HTMLElement;
  let settle: () => void;
  let output: ReturnType<typeof fakeSpeechOutput>;

  const mount = async (voice: boolean): Promise<void> => {
    output = fakeSpeechOutput(voice);
    const app = await mountRatioApp(new FakeSessionState('SignedIn'), '/bar', [
      hostedShellHost(),
      shellSignalsProvider(fakeShellSignals()),
      speechOutputProvider(output),
      conversationChannelProvider(fakeConversationChannel()),
    ]);
    http = TestBed.inject(HttpTestingController);
    element = app.element;
    bar = app.fixture.debugElement.query(By.directive(BarPageComponent)).componentInstance as BarPageComponent;
    settle = (): void => {
      TestBed.tick();
      app.fixture.detectChanges();
    };
    http.match('/api/runs/current').forEach((request) => request.flush({ runIds: [] }));
  };
  const step = async (): Promise<void> => {
    await vi.advanceTimersByTimeAsync(POLL_INTERVAL_MS);
    settle();
  };

  beforeEach(() => vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'] }));
  afterEach(() => vi.useRealTimers());

  it('sends one heard segment, keeps the draft and watches the run while the mode is on', async () => {
    await mount(false);
    bar.onConversation(true);
    type(element, 'half a sentence');
    settle();

    expect(bar.conversationHost!.send(HEARD)).toBe(true);
    const request = http.expectOne(RUNS);
    expect(request.request.body.segments).toEqual(HEARD_BODY);
    request.flush(workingRun(RUN_A, 1));
    settle();
    expect(field(element).value).toBe('half a sentence');
    expect(bar.conversationHost!.busy()).toBe(true);
    expect(bar.conversationHost!.send(HEARD)).toBe(false);

    await step();
    http.expectOne(fullRead).flush(waitingRun(RUN_A, 1));
    expect(bar.conversationHost!.cardOpen()).toBe(true);
    expect(bar.conversationHost!.busy()).toBe(false);

    await step();
    http.expectOne(fullRead).flush(answeredRun(RUN_A, 1));
    expect(bar.conversationHost!.busy()).toBe(false);
    expect(bar.conversationHost!.cardOpen()).toBe(false);
  });

  it('never falls free between sending and reading, whichever read comes back first', async () => {
    await mount(true);
    bar.onConversation(true);
    bar.conversationHost!.send(HEARD);
    expect(bar.conversationHost!.busy()).toBe(true);
    http.expectOne(RUNS).flush(workingRun(RUN_A, 1));
    settle();
    expect(bar.conversationHost!.busy()).toBe(true);

    await step();
    const [first, second] = http.match(fullRead);
    first.flush(answeredRun(RUN_A, 1, 'Nichts.'));
    settle();
    const between = bar.conversationHost!.busy() || output.said().length > 0;
    second.flush(answeredRun(RUN_A, 1, 'Nichts.'));
    settle();

    expect(between).toBe(true);
    expect(output.said()).toEqual(['Nichts.']);
    expect(bar.conversationHost!.busy()).toBe(false);
  });

  it('asks for no run while the mode is off, as before', async () => {
    await mount(false);
    bar.conversationHost!.send(HEARD);
    http.expectOne(RUNS).flush(workingRun(RUN_A, 1));
    settle();
    await step();

    http.expectNone(fullRead);
  });

  it('takes up the run of the conversation when the mode begins', async () => {
    await mount(false);
    bar.conversationHost!.send(HEARD);
    http.expectOne(RUNS).flush(workingRun(RUN_B, 1));
    settle();

    bar.onConversation(true);

    expect(bar.conversationHost!.busy()).toBe(true);
    await step();
    http.expectOne(`${RUNS}/${RUN_B}?after=0`).flush(answeredRun(RUN_B, 1));
    expect(bar.conversationHost!.busy()).toBe(false);
  });

  it('cancels the watched run by the cancel route', async () => {
    await mount(false);
    bar.onConversation(true);
    bar.conversationHost!.send(HEARD);
    http.expectOne(RUNS).flush(workingRun(RUN_A, 1));
    settle();

    bar.conversationHost!.stopRun();

    http.expectOne(`${RUNS}/${RUN_A}/cancel`);
  });
});
