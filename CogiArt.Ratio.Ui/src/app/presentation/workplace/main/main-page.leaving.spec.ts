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
import { answeredRun, RUN_A, RUN_B, workingRun } from '../../../testing/run-fixtures.testing';
import { officialWarning, warningLine } from '../../../testing/warning-fixtures.testing';
import { MainPageComponent } from './main-page.component';

const warned = (runId: string) => ({ ...answeredRun(runId, 1), calls: [warningLine('WarningsFound', [officialWarning()])] });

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

  const answerComes = async (runId = RUN_A): Promise<void> => {
    await vi.advanceTimersByTimeAsync(POLL_INTERVAL_MS);
    http.match((request) => request.url.startsWith(`/api/runs/${runId}`)).forEach((request) => request.flush(warned(runId)));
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
    ['a page on which the house hides the bar', 'barHidden', true],
  ])('is marked and not said after going to %s', async (_name, input, value) => {
    fixture.componentRef.setInput(input, value);
    fixture.detectChanges();
    await answerComes();

    expect(output.said()).toEqual([]);
    expect(TestBed.inject(UnheardWarningsService).runs().has(RUN_A)).toBe(true);
  });

  it('is marked and not said when the words of a spoken conversation are sent while the bar is hidden already', async () => {
    await answerComes();
    output.spoken.length = output.read.length = 0;
    fixture.componentRef.setInput('barHidden', true);
    fixture.detectChanges();

    fixture.componentInstance.send([{ kind: HEARD_SEGMENT_KIND, text: 'And tomorrow?' }]);
    http.expectOne('/api/runs').flush(workingRun(RUN_B, 1));
    await answerComes(RUN_B);

    expect(output.said()).toEqual([]);
    expect(TestBed.inject(UnheardWarningsService).runs().has(RUN_B)).toBe(true);
  });
});
