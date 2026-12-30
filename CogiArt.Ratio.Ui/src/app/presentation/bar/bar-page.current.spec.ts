// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { conversationChannelProvider, fakeConversationChannel } from '../../testing/conversation-channel.testing';
import { FakeSessionState } from '../../testing/fake-session-state.testing';
import { beforeInput, inputEvent } from '../../testing/input-events.testing';
import { mountRatioApp, RatioApp } from '../../testing/ratio-app.testing';
import { composerOf } from '../../testing/request-composer.testing';
import { answeredRun, CURRENT_URL, RUN_A, RUN_B, RUN_C } from '../../testing/run-fixtures.testing';
import { fakeShellSignals, hostedShellHost, shellSignalsProvider } from '../../testing/shell-host.testing';

describe('the bar and the current conversation', () => {
  let channel: ReturnType<typeof fakeConversationChannel>;
  let app: RatioApp;

  beforeEach(() => {
    channel = fakeConversationChannel();
  });

  const http = () => TestBed.inject(HttpTestingController);
  const mount = async (hosted = true): Promise<void> => {
    app = await mountRatioApp(new FakeSessionState('SignedIn'), '/bar', [
      ...(hosted ? [hostedShellHost()] : []),
      shellSignalsProvider(fakeShellSignals()),
      conversationChannelProvider(channel),
    ]);
  };
  const refresh = (): void => {
    TestBed.tick();
    app.fixture.detectChanges();
  };
  const field = (): HTMLTextAreaElement => app.element.querySelector('#ratio-chat-input') as HTMLTextAreaElement;
  const type = (value: string): void => {
    field().dispatchEvent(beforeInput('insertText', value));
    field().value = value;
    field().dispatchEvent(inputEvent('insertText', value));
    refresh();
  };
  const submit = () => {
    type('Hello');
    (app.element.querySelector('ratio-request-composer .kc-bar-send') as HTMLButtonElement).click();
    refresh();
    return http().expectOne('/api/runs');
  };
  const current = (...ids: string[]): void => {
    const request = http().expectOne(CURRENT_URL);
    if (ids.length === 0) request.flush(null, { status: 204, statusText: 'No Content' });
    else request.flush({ runIds: ids });
    refresh();
  };
  const becomeVisible = (): void => {
    document.dispatchEvent(new Event('visibilitychange'));
    refresh();
  };

  it('continues the current conversation after a reload', async () => {
    await mount();
    current(RUN_A, RUN_B);

    expect(submit().request.body.continueRunId).toBe(RUN_B);
  });

  it('forgets the conversation when it becomes visible and there is none any more, keeping the draft', async () => {
    await mount();
    current(RUN_A);
    type('unsent');

    becomeVisible();
    current();

    expect(composerOf(app.fixture).draft()).toBe('unsent');
    expect(submit().request.body.continueRunId).toBeNull();
  });

  it('agrees with the server after a new conversation started while its request was on its way', async () => {
    await mount();
    current(RUN_A);
    const request = submit();
    channel.cleared.next();
    request.flush(answeredRun(RUN_B, 2));
    refresh();
    current(RUN_B);

    expect(submit().request.body.continueRunId).toBe(RUN_B);
  });

  it('continues a run the main window announced', async () => {
    await mount();
    current(RUN_A);
    channel.cleared.next();
    channel.accepted.next({ runId: RUN_B, continuedRunId: null });

    expect(submit().request.body.continueRunId).toBe(RUN_B);
  });

  it('keeps the announced run over an older current answer that arrives afterwards', async () => {
    await mount();
    const asked = http().expectOne(CURRENT_URL);
    channel.accepted.next({ runId: RUN_B, continuedRunId: null });
    asked.flush({ runIds: [RUN_A] });
    refresh();

    expect(submit().request.body.continueRunId).toBe(RUN_B);
  });

  it('ignores a current answer that is older than the last request', async () => {
    await mount();
    const request = http().expectOne(CURRENT_URL);
    submit().flush(answeredRun(RUN_C, 3));
    request.flush({ runIds: [RUN_A] });
    refresh();

    expect(submit().request.body.continueRunId).toBe(RUN_C);
  });

  it('ignores a current answer asked for while a request was on its way and answered after it', async () => {
    await mount();
    current();
    const sending = submit();
    becomeVisible();
    const asked = http().expectOne(CURRENT_URL);
    sending.flush(answeredRun(RUN_C, 3));
    refresh();
    asked.flush({ runIds: [RUN_A] });
    refresh();

    expect(submit().request.body.continueRunId).toBe(RUN_C);
  });

  it('asks for no current conversation in a plain browser', async () => {
    await mount(false);
    becomeVisible();

    http().expectNone(CURRENT_URL);
  });
});
