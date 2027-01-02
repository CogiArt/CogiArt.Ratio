// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { vi } from 'vitest';
import { HelpRequestService } from '../../../application/promises/help-request.service';
import { SpokenAnswerService } from '../../../application/speech/spoken-answer.service';
import { fakeArgumentsLayout } from '../../../testing/arguments-layout.testing';
import { conversationChannelProvider, fakeConversationChannel } from '../../../testing/conversation-channel.testing';
import { beforeInput, inputEvent } from '../../../testing/input-events.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { answeredRun, CLOSE_URL, CURRENT_URL, RUN_A, RUN_B, waitingRun, workingRun } from '../../../testing/run-fixtures.testing';
import { fakeShellSignals, hostedShellHost, shellSignalsProvider } from '../../../testing/shell-host.testing';
import { NewConversationQuestionService } from '../../shared/new-conversation-question.service';
import { MainPageComponent } from './main-page.component';

const HELP = { promiseId: 'line', matter: 'Write the offer', quote: 'I will write it' };
const PREPARED = 'ratio.help.prepared-quote';
const RUNS_URL = '/api/runs';
const BODY = { segments: [{ kind: 'Pasted', text: PREPARED }], continueRunId: null, helpWithPromiseId: 'line', pageReach: 'Own' };

describe('MainPageComponent help with a line', () => {
  let restoreLayout: () => void;
  let fixture: ComponentFixture<MainPageComponent>;
  let channel: ReturnType<typeof fakeConversationChannel>;
  let discard: boolean;

  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const http = (): HttpTestingController => TestBed.inject(HttpTestingController);
  const find = <T extends Element = HTMLElement>(selector: string): T | null => element().querySelector<T>(selector);
  const preview = (): Element | null => find('ratio-help-preview');
  const sendButton = (): HTMLButtonElement => find<HTMLButtonElement>('#ratio-help-send')!;

  async function settle(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  async function mount(hosted = false): Promise<void> {
    channel = fakeConversationChannel();
    discard = true;
    TestBed.configureTestingModule({
      imports: [MainPageComponent],
      providers: [
        ...ratioTestProviders(),
        provideRouter([{ path: '**', children: [] }]),
        conversationChannelProvider(channel),
        { provide: NewConversationQuestionService, useValue: { ask: () => Promise.resolve(discard) } },
        ...(hosted ? [hostedShellHost(), shellSignalsProvider(fakeShellSignals())] : []),
      ],
    });
    fixture = TestBed.createComponent(MainPageComponent);
    await settle();
  }

  async function ask(): Promise<void> {
    TestBed.inject(HelpRequestService).ask(HELP);
    await settle();
  }

  async function press(): Promise<void> {
    sendButton().click();
    await settle();
  }

  async function answer(request: TestRequest, body: object | null = answeredRun(RUN_B, 2)): Promise<void> {
    request.flush(body);
    await settle();
  }

  beforeEach(() => {
    restoreLayout = fakeArgumentsLayout();
  });

  afterEach(() => {
    restoreLayout();
    vi.restoreAllMocks();
    http().match('/api/speech/status');
    http().match('/api/speech/voice');
    http().verify();
  });

  it('shows the text that would go out and sends, closes and overwrites nothing by itself', async () => {
    await mount();
    fixture.componentInstance.runs.set([answeredRun(RUN_A, 1)]);
    const field = find<HTMLTextAreaElement>('#ratio-chat-input')!;
    field.dispatchEvent(beforeInput('insertText', 'Mine'));
    field.value = 'Mine';
    field.dispatchEvent(inputEvent('insertText', 'Mine'));

    await ask();

    expect(find('#ratio-help-text')?.textContent).toBe(PREPARED);
    expect(preview()?.textContent).toContain('ratio.help.line');
    expect(document.activeElement?.id).toBe('ratio-help-heading');
    expect(field.value).toBe('Mine');
    expect(fixture.componentInstance.runs()).toHaveLength(1);
    http().expectNone(CLOSE_URL);
    http().expectNone(RUNS_URL);
  });

  it('sends exactly the shown text as pasted, after closing the shown conversation', async () => {
    await mount();
    fixture.componentInstance.runs.set([answeredRun(RUN_A, 1)]);
    await ask();
    const shown = find('#ratio-help-text')!.textContent;

    await press();
    http().expectNone(RUNS_URL);
    await answer(http().expectOne(CLOSE_URL), null);
    const request = http().expectOne(RUNS_URL);

    expect(request.request.body).toEqual(BODY);
    expect(request.request.body.segments[0].text).toBe(shown);
    await answer(request);
    expect(preview()).toBeNull();
    expect(find('#ratio-help-gone')).toBeNull();
  });

  it('cancels without sending or closing anything', async () => {
    await mount();
    fixture.componentInstance.runs.set([answeredRun(RUN_A, 1)]);
    await ask();

    find<HTMLButtonElement>('#ratio-help-cancel')!.click();
    await settle();

    expect(preview()).toBeNull();
    expect(fixture.componentInstance.runs()).toHaveLength(1);
    expect(document.activeElement?.id).toBe('ratio-conversation');
  });

  it('takes Escape inside the preview for Cancel', async () => {
    await mount();
    fixture.componentInstance.runs.set([answeredRun(RUN_A, 1)]);
    await ask();

    find('#ratio-help-heading')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    await settle();

    expect(preview()).toBeNull();
    expect(document.activeElement?.id).toBe('ratio-conversation');
    http().expectNone(RUNS_URL);
  });

  it('keeps the preview on an Escape that ends a composition', async () => {
    await mount();
    await ask();

    find('#ratio-help-heading')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, isComposing: true }));
    await settle();

    expect(preview()).not.toBeNull();
  });

  it('asks about a waiting card first and leaves everything when the owner says no', async () => {
    await mount();
    fixture.componentInstance.runs.set([waitingRun(RUN_A, 1)]);
    await ask();
    discard = false;

    await press();

    expect(preview()).not.toBeNull();
    http().expectNone(CLOSE_URL);
    discard = true;
    await press();
    await answer(http().expectOne(CLOSE_URL), null);
    await answer(http().expectOne(RUNS_URL));
  });

  it('locks Send and says why while a run works', async () => {
    await mount();
    fixture.componentInstance.runs.set([workingRun(RUN_A, 1)]);
    await ask();

    expect(sendButton().disabled).toBe(true);
    expect(find('#ratio-help-working')).not.toBeNull();
    http().match(() => true);
  });

  it('takes the second click of a double click for no press, neither on Send nor on Cancel', async () => {
    await mount();
    await ask();

    sendButton().dispatchEvent(new MouseEvent('click', { detail: 2 }));
    find('#ratio-help-cancel')!.dispatchEvent(new MouseEvent('click', { detail: 2 }));
    await settle();

    expect(preview()).not.toBeNull();
    http().expectNone(RUNS_URL);
  });

  it('sends once for two presses', async () => {
    await mount();
    await ask();

    sendButton().click();
    sendButton().click();
    await settle();

    await answer(http().expectOne(RUNS_URL));
  });

  it('locks Cancel while its send is on its way and frees it when that fails', async () => {
    await mount();
    await ask();
    const cancel = (): HTMLButtonElement => find<HTMLButtonElement>('#ratio-help-cancel')!;

    await press();
    cancel().click();
    fixture.componentInstance.cancelHelp();
    find('#ratio-help-heading')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    await settle();

    expect(cancel().disabled).toBe(true);
    expect(preview()).not.toBeNull();
    http().expectOne(RUNS_URL).flush(null, { status: 500, statusText: 'Server Error' });
    await settle();
    expect(cancel().disabled).toBe(false);
    cancel().click();
    await settle();
    expect(preview()).toBeNull();
  });

  it('frees Cancel when the closing fails', async () => {
    await mount();
    fixture.componentInstance.runs.set([answeredRun(RUN_A, 1)]);
    await ask();

    await press();
    http().expectOne(CLOSE_URL).flush(null, { status: 500, statusText: 'Server Error' });
    await settle();

    expect(find<HTMLButtonElement>('#ratio-help-cancel')!.disabled).toBe(false);
  });

  it('drops the preview when the page ends', async () => {
    await mount();
    await ask();

    fixture.destroy();

    expect(TestBed.inject(HelpRequestService).preview()).toBeNull();
  });

  it('keeps the preview when the request is refused', async () => {
    await mount();
    await ask();

    await press();
    http().expectOne(RUNS_URL).flush(null, { status: 500, statusText: 'Server Error' });
    await settle();

    expect(preview()).not.toBeNull();
    expect(sendButton().disabled).toBe(false);
  });

  it('sends nothing when closing finds a conversation of the server, and sends on the next press', async () => {
    await mount();
    fixture.componentRef.setInput('restores', true);
    await settle();
    await answer(http().expectOne(CURRENT_URL), null);
    await ask();

    await press();
    await answer(http().expectOne(CURRENT_URL), { runIds: [RUN_A] });
    await answer(http().expectOne((request) => request.url.startsWith(`${RUNS_URL}/${RUN_A}`)), answeredRun(RUN_A, 1));

    expect(preview()).not.toBeNull();
    expect(find<HTMLButtonElement>('#ratio-help-cancel')!.disabled).toBe(false);
    expect(fixture.componentInstance.runs()).toHaveLength(1);
    http().expectNone(RUNS_URL);
    await press();
    await answer(http().expectOne(CLOSE_URL), null);
    const request = http().expectOne(RUNS_URL);
    expect(request.request.body).toEqual(BODY);
    await answer(request);
  });

  it('never takes a heard word for the button: it goes out as heard words and the preview stays', async () => {
    await mount();
    await ask();

    fixture.componentInstance.conversationHost.send({ text: 'Senden' } as never);
    await settle();
    const request = http().expectOne(RUNS_URL);

    expect(request.request.body).toEqual({ segments: [{ kind: 'Heard', text: 'Senden' }], continueRunId: null, pageReach: 'Own' });
    await answer(request);
    expect(preview()).not.toBeNull();
  });

  it('says in one line that the promise is no longer open, until the next send', async () => {
    await mount();
    await ask();
    await press();
    await answer(http().expectOne(RUNS_URL), { ...answeredRun(RUN_B, 1), helpDropped: true });

    expect(find('#ratio-help-gone')?.textContent).toContain('ratio.help.gone');
    fixture.componentInstance.send([{ kind: 'Speech', text: 'Go on' }]);
    await settle();
    expect(find('#ratio-help-gone')).toBeNull();
    await answer(http().expectOne(RUNS_URL), answeredRun(RUN_A, 2));
  });

  it('takes the line away when the bar of the client sends next', async () => {
    await mount(true);
    await ask();
    await press();
    await answer(http().expectOne(RUNS_URL), { ...answeredRun(RUN_B, 1), helpDropped: true });
    expect(find('#ratio-help-gone')).not.toBeNull();

    channel.accepted.next({ runId: RUN_A, continuedRunId: RUN_B });
    await settle();

    expect(find('#ratio-help-gone')).toBeNull();
    http().match(() => true);
  });

  it('keeps the preview over a page change and drops it at a sign-out', async () => {
    await mount();
    await ask();

    fixture.componentRef.setInput('visible', false);
    await settle();
    fixture.componentRef.setInput('visible', true);
    await settle();
    expect(preview()).not.toBeNull();

    channel.signedOut.next();
    await settle();
    expect(preview()).toBeNull();
    http().match(() => true);
  });

  it('tells the other windows about the new run and reads nothing aloud inside the client shell', async () => {
    const prepared = vi.spyOn(SpokenAnswerService.prototype, 'prepare');
    const followed = vi.spyOn(SpokenAnswerService.prototype, 'follow');
    await mount(true);
    fixture.componentInstance.runs.set([answeredRun(RUN_A, 1)]);
    await ask();

    await press();
    await answer(http().expectOne(CLOSE_URL), null);
    const request = http().expectOne(RUNS_URL);
    expect(request.request.body).toEqual(BODY);
    await answer(request);

    expect(channel.announceCleared).toHaveBeenCalledOnce();
    expect(channel.announceAccepted).toHaveBeenCalledWith(RUN_B, null);
    expect(channel.announceCleared.mock.invocationCallOrder[0]).toBeLessThan(channel.announceAccepted.mock.invocationCallOrder[0]);
    expect(prepared).not.toHaveBeenCalled();
    expect(followed).not.toHaveBeenCalled();
    expect(find('#ratio-chat-input')).toBeNull();
    http().match(() => true);
  });
});
