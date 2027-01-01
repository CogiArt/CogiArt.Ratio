// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The voice of Ratio while the owner moves between its pages: inside a frame the house hides the bar on the settings, so nothing is said
 * there; on every other page an accepted request shows the conversation and is read.
 */
import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { UnheardWarningsService } from '../../../application/speech/unheard-warnings.service';
import { POLL_INTERVAL_MS } from '../../../domain/constants/run.constants';
import { FakeSessionState } from '../../../testing/fake-session-state.testing';
import { fakeSpeechOutput, speechOutputProvider } from '../../../testing/fake-speech-output.testing';
import { beforeInput, inputEvent } from '../../../testing/input-events.testing';
import { mountRatioApp, RatioApp } from '../../../testing/ratio-app.testing';
import { answeredRun, RUN_A, workingRun } from '../../../testing/run-fixtures.testing';
import { officialWarning, warningLine } from '../../../testing/warning-fixtures.testing';

const ANSWER = 'All done.';
const WARNED = { ...answeredRun(RUN_A, 1, ANSWER), calls: [warningLine('WarningsFound', [officialWarning()])] };
const SETTINGS = '/settings';
const CONVERSATION = '/ratio?conversation=current';

describe('the voice of a request sent from another page', () => {
  const outside = { report: () => undefined, onAction: () => () => undefined, othersUnsaved: () => false };
  // The settings page shows the state of the voice as well.
  const voice = () => Object.assign(fakeSpeechOutput(), { refreshing: () => false });
  let app: RatioApp;
  let output: ReturnType<typeof voice>;

  const mount = async (url: string, framed: boolean): Promise<void> => {
    output = voice();
    app = await mountRatioApp(new FakeSessionState('SignedIn'), url, [
      speechOutputProvider(output),
      ...(framed ? [{ provide: KC_FRAME_OUTSIDE, useValue: outside }] : []),
    ]);
  };
  const send = (): void => {
    const field = app.element.querySelector('#ratio-chat-input') as HTMLTextAreaElement;
    field.dispatchEvent(beforeInput('insertText', 'Hello'));
    field.value = 'Hello';
    field.dispatchEvent(inputEvent('insertText', 'Hello'));
    app.fixture.detectChanges();
    (app.element.querySelector('.kc-bar-send') as HTMLButtonElement).click();
  };
  const acceptAndAnswer = async (): Promise<void> => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'] });
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/runs').flush(workingRun(RUN_A, 1));
    await vi.advanceTimersByTimeAsync(0);
    app.fixture.detectChanges();
    await vi.advanceTimersByTimeAsync(POLL_INTERVAL_MS);
    http.match((request) => request.url.startsWith(`/api/runs/${RUN_A}`)).forEach((request) => request.flush(WARNED));
    await vi.advanceTimersByTimeAsync(0);
  };

  afterEach(() => vi.useRealTimers());

  it.each(['/memory', '/overview', '/ratio', CONVERSATION])(
    'says nothing on the settings of the house and marks the warning when it was sent from %s',
    async (url) => {
      await mount(url, true);
      send();
      await app.go(SETTINGS);
      await acceptAndAnswer();

      expect(app.router.url).toBe(SETTINGS);
      expect(output.said()).toEqual([]);
      expect(TestBed.inject(UnheardWarningsService).runs().has(RUN_A)).toBe(true);
    },
  );

  it.each<[string, string, string, boolean]>([
    ['the memory inside a frame', '/memory', '/memory', true],
    ['the profile inside a frame', '/memory', '/profile', true],
    ['the settings of Ratio alone', '/memory', SETTINGS, false],
  ])('shows the conversation and reads the answer when the owner waits on %s', async (_name, from, to, framed) => {
    await mount(from, framed);
    send();
    await app.go(to);
    await acceptAndAnswer();

    expect(app.router.url).toBe(CONVERSATION);
    expect(output.said().join(' ')).toContain(ANSWER);
    expect(TestBed.inject(UnheardWarningsService).runs().size).toBe(0);
  });
});
