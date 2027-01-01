// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A warning that comes after the owner left the conversation: nothing is said on the other page, and the run is marked as not read.
 */
import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { UnheardWarningsService } from '../../../application/speech/unheard-warnings.service';
import { POLL_INTERVAL_MS } from '../../../domain/constants/run.constants';
import { HEARD_SEGMENT_KIND } from '../../../domain/constants/heard.constants';
import { conversationChannelProvider, fakeConversationChannel } from '../../../testing/conversation-channel.testing';
import { fakeSpeechOutput, speechOutputProvider } from '../../../testing/fake-speech-output.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { answeredRun, RUN_A, workingRun } from '../../../testing/run-fixtures.testing';
import { officialWarning, warningLine } from '../../../testing/warning-fixtures.testing';
import { MainPageComponent } from './main-page.component';

const WARNED = { ...answeredRun(RUN_A, 1), calls: [warningLine('WarningsFound', [officialWarning()])] };

describe('a warning that comes after the owner left the conversation', () => {
  let fixture: ComponentFixture<MainPageComponent>;
  let http: HttpTestingController;
  let output: ReturnType<typeof fakeSpeechOutput>;

  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'] });
    output = fakeSpeechOutput();
    TestBed.configureTestingModule({
      imports: [MainPageComponent],
      providers: [...ratioTestProviders(), provideRouter([]), speechOutputProvider(output), conversationChannelProvider(fakeConversationChannel())],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(MainPageComponent);
    fixture.detectChanges();
    fixture.componentInstance.send([{ kind: HEARD_SEGMENT_KIND, text: 'Is there a warning?' }]);
    http.expectOne('/api/runs').flush(workingRun(RUN_A, 1));
    fixture.detectChanges();
  });

  afterEach(() => vi.useRealTimers());

  const answerComes = async (): Promise<void> => {
    await vi.advanceTimersByTimeAsync(POLL_INTERVAL_MS);
    http.match((request) => request.url.startsWith(`/api/runs/${RUN_A}`)).forEach((request) => request.flush(WARNED));
    await vi.advanceTimersByTimeAsync(0);
  };

  it('is said while the owner stays (the control of the tests below)', async () => {
    await answerComes();

    expect(output.said()).not.toEqual([]);
    expect(TestBed.inject(UnheardWarningsService).runs().size).toBe(0);
  });

  it.each([
    ['another page', 'visible', false],
    ['the list', 'view', 'list'],
    ['a past conversation', 'view', 'past'],
  ])('is marked and not said after going to %s', async (_name, input, value) => {
    fixture.componentRef.setInput(input, value);
    fixture.detectChanges();
    await answerComes();

    expect(output.said()).toEqual([]);
    expect(TestBed.inject(UnheardWarningsService).runs().has(RUN_A)).toBe(true);
  });
});
