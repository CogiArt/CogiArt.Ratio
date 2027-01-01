// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The hosted bar whose answer is no longer wanted aloud (folded, the role icon, the answer hidden): it falls silent for that run, but a
 * later official warning is marked; the next request is read again.
 */
import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { UnheardWarningsService } from '../../application/speech/unheard-warnings.service';
import { POLL_INTERVAL_MS } from '../../domain/constants/run.constants';
import { conversationChannelProvider, fakeConversationChannel } from '../../testing/conversation-channel.testing';
import { FakeSessionState } from '../../testing/fake-session-state.testing';
import { fakeSpeechOutput, speechOutputProvider } from '../../testing/fake-speech-output.testing';
import { beforeInput, inputEvent } from '../../testing/input-events.testing';
import { mountRatioApp, RatioApp } from '../../testing/ratio-app.testing';
import { answeredRun, RUN_A, RUN_B, workingRun } from '../../testing/run-fixtures.testing';
import { fakeShellSignals, hostedShellHost, shellSignalsProvider } from '../../testing/shell-host.testing';
import { officialWarning, warningLine } from '../../testing/warning-fixtures.testing';
import { BarPageComponent } from './bar-page.component';

const warned = (runId: string) => ({ ...answeredRun(runId, 1), calls: [warningLine('WarningsFound', [officialWarning()])] });

describe('the voice of the hosted bar', () => {
  let app: RatioApp;
  let http: HttpTestingController;
  let output: ReturnType<typeof fakeSpeechOutput>;
  let page: BarPageComponent;

  beforeEach(async () => {
    output = fakeSpeechOutput();
    app = await mountRatioApp(new FakeSessionState('SignedIn'), '/bar', [
      hostedShellHost(),
      shellSignalsProvider(fakeShellSignals()),
      conversationChannelProvider(fakeConversationChannel()),
      speechOutputProvider(output),
    ]);
    http = TestBed.inject(HttpTestingController);
    page = app.fixture.debugElement.query((node) => node.componentInstance instanceof BarPageComponent).componentInstance as BarPageComponent;
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'] });
  });

  afterEach(() => {
    vi.useRealTimers();
    http.match(() => true);
  });

  const send = async (runId: string): Promise<void> => {
    const field = app.element.querySelector('#ratio-chat-input') as HTMLTextAreaElement;
    field.dispatchEvent(beforeInput('insertText', 'Hello'));
    field.value = 'Hello';
    field.dispatchEvent(inputEvent('insertText', 'Hello'));
    app.fixture.detectChanges();
    (app.element.querySelector('ratio-request-composer .kc-bar-send') as HTMLButtonElement).click();
    http.expectOne('/api/runs').flush(workingRun(runId, 1));
    await vi.advanceTimersByTimeAsync(0);
    app.fixture.detectChanges();
  };
  const answerComes = async (runId: string): Promise<void> => {
    await vi.advanceTimersByTimeAsync(POLL_INTERVAL_MS);
    http.match((request) => request.url.startsWith(`/api/runs/${runId}`)).forEach((request) => request.flush(warned(runId)));
    await vi.advanceTimersByTimeAsync(0);
  };
  const marked = (): string[] => [...TestBed.inject(UnheardWarningsService).runs()];

  it.each<[string, () => void]>([
    ['the bar is folded', () => page.fold()],
    ['the role icon is pressed', () => page.pressRoleIcon()],
    ['the answer is hidden', () => page.toggleAnswer()],
  ])('marks a later warning without a word when %s, and reads the next answer', async (_name, leave) => {
    await send(RUN_A);
    expect(page.answerShown()).toBe(true);
    leave();
    await answerComes(RUN_A);
    expect(output.said()).toEqual([]);
    expect(marked()).toEqual([RUN_A]);

    await send(RUN_B);
    await answerComes(RUN_B);
    expect(output.said()).not.toEqual([]);
    expect(marked()).toEqual([RUN_A]);
  });
});
