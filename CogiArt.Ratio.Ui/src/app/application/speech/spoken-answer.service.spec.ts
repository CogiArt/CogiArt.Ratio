// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SpeechInput } from '@cogiart/common/speech';
import { fakeShellBridge, shellBridgeProvider } from '../../testing/fake-shell-bridge.testing';
import { conversationChannelProvider, fakeConversationChannel } from '../../testing/conversation-channel.testing';
import { fakeSpeechOutput, speechOutputProvider } from '../../testing/fake-speech-output.testing';
import { ratioTestProviders } from '../../testing/ratio-test-providers.testing';
import { answeredRun, CARD_A, CARD_B, RUN_A, waitingRun, workingRun } from '../../testing/run-fixtures.testing';
import { warningLine } from '../../testing/warning-fixtures.testing';
import { hostedShellHost } from '../../testing/shell-host.testing';
import { POLL_INTERVAL_MS, POLL_RETRIES, POLL_TALK_INTERVAL_MS, POLL_TALK_LIMIT_MS } from '../../domain/constants/run.constants';
import { OTHER_RECORDING_TIMEOUT_MS } from '../../domain/constants/voice.constants';
import { RunView } from '../../domain/models/runs/run-view.interface';
import { SpokenAnswerService } from './spoken-answer.service';

const URL = `/api/runs/${RUN_A}?after=0`;
const RECORDER_A = '11111111-1111-4111-8111-111111111111';
const RECORDER_B = '22222222-2222-4222-8222-222222222222';

describe('SpokenAnswerService', () => {
  let output: ReturnType<typeof fakeSpeechOutput>;
  let channel: ReturnType<typeof fakeConversationChannel>;
  let bridge: ReturnType<typeof fakeShellBridge>;
  let service: SpokenAnswerService;
  let http: HttpTestingController;
  let visibility: DocumentVisibilityState;

  const setup = (hosted = false, spokenReplies = true): void => {
    output = fakeSpeechOutput(spokenReplies);
    channel = fakeConversationChannel();
    bridge = fakeShellBridge();
    TestBed.configureTestingModule({
      providers: [
        ...ratioTestProviders(),
        SpokenAnswerService,
        speechOutputProvider(output),
        conversationChannelProvider(channel),
        shellBridgeProvider(bridge),
        ...(hosted ? [hostedShellHost()] : []),
      ],
    });
    service = TestBed.inject(SpokenAnswerService);
    http = TestBed.inject(HttpTestingController);
  };
  const poll = (run: RunView): void => {
    vi.advanceTimersByTime(POLL_INTERVAL_MS);
    http.expectOne(URL).flush(run);
  };
  const quiet = (): void => {
    vi.advanceTimersByTime(POLL_INTERVAL_MS * 3);
    http.expectNone(URL);
  };
  const send = (): void => {
    service.prepare();
    service.follow(RUN_A);
  };

  beforeEach(() => {
    visibility = 'visible';
    Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => visibility });
    vi.useFakeTimers();
  });

  afterEach(() => {
    Reflect.deleteProperty(document, 'visibilityState');
    vi.useRealTimers();
    http.verify();
  });

  it('opens the audio in the send and reads the answer once when it is there, then stops asking', () => {
    setup();

    send();
    expect(output.prepare).toHaveBeenCalledTimes(1);
    poll(workingRun(RUN_A, 1));
    expect(output.said()).toEqual([]);
    poll(answeredRun(RUN_A, 1, 'Hello owner.'));

    expect(output.spoken).toEqual(['Hello owner.']);
    expect(output.readAutomatically).not.toHaveBeenCalled();
    quiet();
  });

  it.each([false, true])('reads the warnings of a run that stopped without an answer (conversation mode: %s)', (talking) => {
    setup();
    service.watchConversation(() => talking);
    send();

    vi.advanceTimersByTime(talking ? POLL_TALK_INTERVAL_MS : POLL_INTERVAL_MS);
    http.expectOne(URL).flush({
      ...answeredRun(RUN_A, 1),
      status: 'Stopped',
      stopReason: 'ModelFailed',
      messages: [{ role: 'Owner', text: 'q', segments: [] }],
      calls: [warningLine('WarningsFailed')],
    });

    expect(output.said()).toEqual(['ratio.call-line.warnings-failed']);
    quiet();
  });

  it('says new warnings before the announcement of a card, once only', () => {
    setup();
    send();
    const calls = [warningLine('WarningsFailed')];

    output.append.mockReturnValueOnce(true);
    poll({ ...waitingRun(RUN_A, 1, CARD_A), calls });
    poll({ ...waitingRun(RUN_A, 1, CARD_A), calls });

    expect(output.spoken).toEqual(['ratio.call-line.warnings-failed']);
    expect(output.append).toHaveBeenCalledTimes(1);
    expect(output.append.mock.calls[0][0].startsWith('ratio.voice.waiting')).toBe(true);
    channel.cardSettled.next();
    expect(output.stop).not.toHaveBeenCalled();
    poll({ ...answeredRun(RUN_A, 1, 'Done.'), calls });

    expect(output.said().slice(1)).toEqual(['Done.']);
  });

  it('does not ask for anything while spoken replies are off', () => {
    setup(false, false);

    send();

    quiet();
    expect(output.said()).toEqual([]);
  });

  it('says nothing for a run it was not asked to follow from a send', () => {
    setup();

    service.follow(RUN_A);

    quiet();
  });

  it('announces a waiting card once and reads the answer after the owner decided elsewhere', () => {
    setup();
    send();

    poll(waitingRun(RUN_A, 1, CARD_A));
    poll(waitingRun(RUN_A, 1, CARD_A));
    expect(output.spoken).toHaveLength(1);
    expect(output.spoken[0]).toContain('ratio.voice.waiting');
    poll(workingRun(RUN_A, 1));
    poll(waitingRun(RUN_A, 1, CARD_B));
    poll(answeredRun(RUN_A, 1, 'Done.'));

    expect(output.spoken).toHaveLength(1);
    expect(output.read).toHaveLength(2);
    expect(output.read[1]).toBe('Done.');
    quiet();
  });

  it('stops quietly when the run stopped without an answer', () => {
    setup();
    send();

    poll({ ...answeredRun(RUN_A, 1), status: 'Stopped' });

    expect(output.said()).toEqual([]);
    quiet();
  });

  it('does not speak a run it was silenced on', () => {
    setup();
    send();

    service.silence();

    expect(output.stop).toHaveBeenCalled();
    quiet();
  });

  it.each(['signedOut', 'cleared'] as const)('falls silent and asks no more when the other window says %s', (event) => {
    setup();
    send();

    channel[event].next();

    expect(output.stop).toHaveBeenCalled();
    quiet();
  });

  it.each(['closed', 'speaking'] as const)('falls silent, says nothing more and asks on when the other window says %s', (event) => {
    setup();
    send();

    channel[event].next();

    expect(output.stop).toHaveBeenCalled();
    poll(answeredRun(RUN_A, 1, 'Done.'));
    expect(output.said()).toEqual([]);
    quiet();
  });

  it('stops the announcement, not the following, when the card was decided elsewhere', () => {
    setup();
    send();
    poll(waitingRun(RUN_A, 1, CARD_A));
    output.stop.mockClear();

    channel.cardSettled.next();

    expect(output.stop).toHaveBeenCalledTimes(1);
    poll(answeredRun(RUN_A, 1, 'Done.'));
    expect(output.read).toEqual(['Done.']);
  });

  it('keeps the answer running when the news that the card was decided comes after it', () => {
    setup();
    send();
    poll(waitingRun(RUN_A, 1, CARD_A));
    poll(answeredRun(RUN_A, 1, 'Done.'));
    output.stop.mockClear();

    channel.cardSettled.next();

    expect(output.stop).not.toHaveBeenCalled();
  });

  it('is silent for the run it left and reads the next one when the bar is shown again', () => {
    setup(true);
    send();
    visibility = 'hidden';
    document.dispatchEvent(new Event('visibilitychange'));
    visibility = 'visible';
    document.dispatchEvent(new Event('visibilitychange'));
    poll(answeredRun(RUN_A, 1, 'Unread.'));
    expect(output.said()).toEqual([]);

    send();
    poll(answeredRun(RUN_A, 1, 'Read.'));
    expect(output.said()).toEqual(['Read.']);
  });

  const leavings: [string, () => void][] = [
    [
      'the hosted window is hidden',
      () => {
        visibility = 'hidden';
        document.dispatchEvent(new Event('visibilitychange'));
      },
    ],
    ['the shell folds the bar', () => bridge.post({ type: 'folded' } as never)],
  ];

  it.each(leavings)('falls silent, says nothing more, asks on and marks a later warning once when %s', (_name, end) => {
    setup(true);
    send();
    end();
    expect(output.stop).toHaveBeenCalled();

    const calls = [warningLine('WarningsFailed')];
    poll({ ...waitingRun(RUN_A, 1, CARD_A), calls });
    poll({ ...answeredRun(RUN_A, 1, 'Done.'), calls });

    expect(output.said()).toEqual([]);
    expect(channel.announceWarningUnheard).toHaveBeenCalledExactlyOnceWith(RUN_A);
    quiet();
  });

  it.each(leavings)('marks a warning that is read when %s', async (_name, end) => {
    setup(true);
    let stopped: (heard: 'stopped') => void = () => undefined;
    output.whenHeard.mockReturnValue(new Promise((resolve) => (stopped = resolve)));
    output.stop.mockImplementation(() => stopped('stopped'));
    send();
    poll({ ...waitingRun(RUN_A, 1, CARD_A), calls: [warningLine('WarningsFailed')] });

    end();
    await vi.advanceTimersByTimeAsync(0);

    expect(channel.announceWarningUnheard).toHaveBeenCalledExactlyOnceWith(RUN_A);
  });

  it('says nothing while the recording of this window is not idle', () => {
    setup();
    let recording = true;
    service.watchRecording(() => recording);
    send();

    poll(waitingRun(RUN_A, 1, CARD_A));
    expect(output.said()).toEqual([]);
    recording = false;
    poll(answeredRun(RUN_A, 1, 'Done.'));

    expect(output.said()).toEqual(['Done.']);
  });

  it('falls silent when another window starts to record', () => {
    setup();
    send();

    channel.recordingStarted.next(RECORDER_A);

    expect(output.stop).toHaveBeenCalled();
    quiet();
  });

  it('does not start to speak while another window records, until every recording there ended', () => {
    setup();
    channel.recordingStarted.next(RECORDER_A);
    channel.recordingStarted.next(RECORDER_B);
    send();
    channel.recordingEnded.next(RECORDER_A);
    poll(waitingRun(RUN_A, 1, CARD_A));
    expect(output.said()).toEqual([]);

    channel.recordingEnded.next(RECORDER_B);
    poll(answeredRun(RUN_A, 1, 'Done.'));

    expect(output.said()).toEqual(['Done.']);
  });

  it('forgets a recording of a window that closed without saying so, after the longest a recording lasts', () => {
    setup();
    channel.recordingStarted.next(RECORDER_A);
    vi.advanceTimersByTime(OTHER_RECORDING_TIMEOUT_MS - POLL_INTERVAL_MS - 1);
    send();
    poll(workingRun(RUN_A, 1));
    expect(OTHER_RECORDING_TIMEOUT_MS).toBeGreaterThan(SpeechInput.RECORDING_SECONDS * 1000);
    vi.advanceTimersByTime(1);
    poll(answeredRun(RUN_A, 1, 'Done.'));

    expect(output.said()).toEqual(['Done.']);
  });

  it('tells the other windows when this one starts to speak', () => {
    setup();

    output.speaking.set(true);
    TestBed.tick();

    expect(channel.announceSpeaking).toHaveBeenCalledTimes(1);
  });

  it('gives up on a run the server no longer knows', () => {
    setup();
    send();
    vi.advanceTimersByTime(POLL_INTERVAL_MS);
    http.expectOne(URL).flush(null, { status: 404, statusText: 'Not Found' });

    quiet();
  });
});

describe('SpokenAnswerService and the spoken conversation', () => {
  let output: ReturnType<typeof fakeSpeechOutput>;
  let channel: ReturnType<typeof fakeConversationChannel>;
  let service: SpokenAnswerService;
  let http: HttpTestingController;

  const setup = (spokenReplies = true): void => {
    output = fakeSpeechOutput(spokenReplies);
    channel = fakeConversationChannel();
    TestBed.configureTestingModule({
      providers: [
        ...ratioTestProviders(),
        SpokenAnswerService,
        speechOutputProvider(output),
        conversationChannelProvider(channel),
        shellBridgeProvider(fakeShellBridge()),
      ],
    });
    service = TestBed.inject(SpokenAnswerService);
    http = TestBed.inject(HttpTestingController);
  };
  const poll = (run: RunView): void => {
    vi.advanceTimersByTime(POLL_INTERVAL_MS);
    http.expectOne(URL).flush(run);
  };

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => {
    vi.useRealTimers();
    http.verify();
  });

  it('owes the answer from the send until it was handed to the voice, also across a card', async () => {
    setup();
    service.prepare();
    expect(service.owed()).toBe(true);
    service.follow(RUN_A);
    poll(waitingRun(RUN_A, 1));
    expect(service.owed()).toBe(true);
    poll(answeredRun(RUN_A, 1, 'Done.'));
    await vi.advanceTimersByTimeAsync(0);

    expect(service.owed()).toBe(false);
  });

  it('owes nothing when nothing is spoken, or when it is silenced or the run cannot be read', () => {
    setup(false);
    service.prepare();
    expect(service.owed()).toBe(false);
    TestBed.resetTestingModule();

    setup();
    service.prepare();
    service.silence();
    expect(service.owed()).toBe(false);
    service.prepare();
    service.follow(RUN_A);
    vi.advanceTimersByTime(POLL_INTERVAL_MS);
    http.expectOne(URL).flush(null, { status: 404, statusText: 'Not Found' });
    expect(service.owed()).toBe(false);
  });

  it('owes a later answer until the reading without a click has really begun', async () => {
    setup();
    let begin: (value: boolean) => void = () => undefined;
    output.readAutomatically.mockImplementation(() => new Promise<boolean>((resolve) => (begin = resolve)));
    service.prepare();
    service.conversationBegins();
    service.follow(RUN_A);
    poll(answeredRun(RUN_A, 1, 'Later.'));

    expect(output.readAutomatically).toHaveBeenCalled();
    expect(service.owed()).toBe(true);
    begin(true);
    await vi.advanceTimersByTimeAsync(0);
    expect(service.owed()).toBe(false);
  });

  const settled = (status: RunView['status'], extra: Partial<RunView> = {}): RunView => ({ ...answeredRun(RUN_A, 2), status, ...extra });

  it.each([
    ['was stopped, its card still listed', settled('Stopped', { pending: waitingRun(RUN_A, 2).pending, messages: [] })],
    ['was stopped after a rejected or expired card', settled('Stopped', { messages: [] })],
    ['was answered without a word', answeredRun(RUN_A, 2, '  ')],
  ])('owes nothing any more once the run %s', async (_case, run) => {
    setup();
    service.prepare();
    service.follow(RUN_A);
    poll(run);
    await vi.advanceTimersByTimeAsync(0);

    expect(service.owed()).toBe(false);
  });

  it('owes nothing when the voice was switched off meanwhile', async () => {
    setup();
    service.prepare();
    service.follow(RUN_A);
    output.enabled.set(false);
    poll(answeredRun(RUN_A, 1, 'Late.'));
    await vi.advanceTimersByTimeAsync(0);

    expect(service.owed()).toBe(false);
  });

  it('owes nothing once the reads have failed to the end', () => {
    setup();
    service.prepare();
    service.follow(RUN_A);
    for (let attempt = 0; attempt <= POLL_RETRIES; attempt++) {
      vi.advanceTimersByTime(attempt === 0 ? POLL_INTERVAL_MS : POLL_INTERVAL_MS * 2);
      http.expectOne(URL).flush(null, { status: 500, statusText: 'Error' });
    }

    expect(service.owed()).toBe(false);
  });

  it('owes nothing when the browser refuses to read without a click', async () => {
    setup();
    output.readAutomatically.mockImplementation(() => Promise.resolve(false));
    service.prepare();
    service.conversationBegins();
    service.follow(RUN_A);
    poll(answeredRun(RUN_A, 1, 'Unread.'));
    await vi.advanceTimersByTimeAsync(0);

    expect(service.owed()).toBe(false);
  });

  it.each(['cleared', 'closed', 'signedOut'] as const)('owes nothing after another window says %s', (event) => {
    setup();
    service.prepare();
    service.follow(RUN_A);
    channel[event].next();

    expect(service.owed()).toBe(false);
  });

  it('reads the next answer without the audio of the send once the mode has ended during the run', async () => {
    setup();
    service.prepare();
    service.follow(RUN_A);

    service.conversationEnds();
    poll(answeredRun(RUN_A, 1, 'Late.'));
    await vi.advanceTimersByTimeAsync(0);

    expect(output.read).toEqual(['Late.']);
  });

  it('says that its voice ended when the window is closed while it reads', () => {
    setup();
    output.speaking.set(true);
    TestBed.tick();

    window.dispatchEvent(new Event('pagehide'));

    expect(channel.announceSpeakingEnded).toHaveBeenCalled();
  });

  it('tells the other windows when its voice stops again', () => {
    setup();
    output.speaking.set(true);
    TestBed.tick();
    expect(channel.announceSpeaking).toHaveBeenCalledTimes(1);
    expect(channel.announceSpeakingEnded).not.toHaveBeenCalled();

    output.speaking.set(false);
    TestBed.tick();

    expect(channel.announceSpeakingEnded).toHaveBeenCalledTimes(1);
  });
});

describe('SpokenAnswerService in the conversation mode: how often it reads', () => {
  let output: ReturnType<typeof fakeSpeechOutput>;
  let service: SpokenAnswerService;
  let http: HttpTestingController;
  let talks: boolean;

  const setup = (mode = true): void => {
    output = fakeSpeechOutput(true);
    TestBed.configureTestingModule({
      providers: [
        ...ratioTestProviders(),
        SpokenAnswerService,
        speechOutputProvider(output),
        conversationChannelProvider(fakeConversationChannel()),
        shellBridgeProvider(fakeShellBridge()),
      ],
    });
    service = TestBed.inject(SpokenAnswerService);
    http = TestBed.inject(HttpTestingController);
    talks = mode;
    service.watchConversation(() => talks);
  };
  const endMode = (): void => {
    talks = false;
    service.conversationEnds();
  };
  const send = (): void => {
    service.prepare();
    service.follow(RUN_A);
  };
  const nothingFor = (milliseconds: number): void => {
    vi.advanceTimersByTime(milliseconds);
    http.expectNone(URL);
  };
  const readAfter = (milliseconds: number) => {
    nothingFor(milliseconds - 1);
    vi.advanceTimersByTime(1);
    return http.expectOne(URL);
  };
  const fail = (milliseconds: number, status = 500): void => readAfter(milliseconds).flush(null, { status, statusText: 'Error' });

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => {
    vi.useRealTimers();
    http.verify();
  });

  it('reads first after 300 ms and says the answer', () => {
    setup();
    send();

    readAfter(POLL_TALK_INTERVAL_MS).flush(answeredRun(RUN_A, 1, 'Quick.'));

    expect(output.said()).toEqual(['Quick.']);
    nothingFor(POLL_INTERVAL_MS * 3);
  });

  it('asks no second time while a read is open', () => {
    setup();
    send();
    const open = readAfter(POLL_TALK_INTERVAL_MS);

    nothingFor(POLL_INTERVAL_MS * 3);

    open.flush(answeredRun(RUN_A, 1, 'Slow.'));
  });

  it('reads every second again after 10 s', () => {
    setup();
    send();
    const quickReads = Math.floor((POLL_TALK_LIMIT_MS - 1) / POLL_TALK_INTERVAL_MS);
    for (let read = 0; read < quickReads; read++) readAfter(POLL_TALK_INTERVAL_MS).flush(workingRun(RUN_A, 1));

    readAfter(POLL_TALK_LIMIT_MS - quickReads * POLL_TALK_INTERVAL_MS).flush(workingRun(RUN_A, 1));
    readAfter(POLL_INTERVAL_MS).flush(workingRun(RUN_A, 1));
    readAfter(POLL_INTERVAL_MS).flush(answeredRun(RUN_A, 1, 'At last.'));
  });

  it('reads every second as soon as a card waits, also once the card was decided', () => {
    setup();
    send();
    readAfter(POLL_TALK_INTERVAL_MS).flush(waitingRun(RUN_A, 1, CARD_A));

    readAfter(POLL_INTERVAL_MS - POLL_TALK_INTERVAL_MS).flush(workingRun(RUN_A, 1));
    readAfter(POLL_INTERVAL_MS).flush(answeredRun(RUN_A, 1, 'Done.'));
  });

  it('reads every second once the mode ended, also when a new one begins during the run', () => {
    setup();
    send();
    readAfter(POLL_TALK_INTERVAL_MS).flush(workingRun(RUN_A, 1));

    endMode();
    talks = true;
    service.conversationBegins();

    readAfter(POLL_INTERVAL_MS - POLL_TALK_INTERVAL_MS).flush(workingRun(RUN_A, 1));
    readAfter(POLL_INTERVAL_MS).flush(answeredRun(RUN_A, 1, 'Done.'));
  });

  it('reads every second for a send after the mode ended', () => {
    setup();
    endMode();
    send();

    readAfter(POLL_INTERVAL_MS).flush(answeredRun(RUN_A, 1, 'Done.'));
  });

  it('is quick again for the next send of the same talk, also after it was silenced', () => {
    setup();
    send();
    readAfter(POLL_TALK_INTERVAL_MS).flush(answeredRun(RUN_A, 1, 'One.'));

    send();
    readAfter(POLL_TALK_INTERVAL_MS).flush(workingRun(RUN_A, 1));
    service.silence();
    send();
    readAfter(POLL_TALK_INTERVAL_MS).flush(answeredRun(RUN_A, 1, 'Three.'));
  });

  it('reads first after a second outside the mode', () => {
    setup(false);
    send();

    readAfter(POLL_INTERVAL_MS).flush(workingRun(RUN_A, 1));
    readAfter(POLL_INTERVAL_MS).flush(answeredRun(RUN_A, 1, 'Done.'));
  });

  it('gives up on failing reads no sooner than at the usual pace, after the same number of retries', () => {
    setup();
    send();

    fail(POLL_TALK_INTERVAL_MS);
    for (let retry = 1; retry <= POLL_RETRIES; retry++) {
      expect(service.owed()).toBe(true);
      fail(retry === 1 ? POLL_INTERVAL_MS * 3 : POLL_INTERVAL_MS * 2);
    }

    expect(service.owed()).toBe(false);
    nothingFor(POLL_INTERVAL_MS * 5);
  });

  it('stays at the usual pace after a failed read', () => {
    setup();
    send();
    fail(POLL_TALK_INTERVAL_MS);

    readAfter(POLL_INTERVAL_MS * 3).flush(workingRun(RUN_A, 1));

    readAfter(POLL_INTERVAL_MS).flush(answeredRun(RUN_A, 1, 'Done.'));
  });

  it('gives up at once on a run the server no longer knows', () => {
    setup();
    send();

    fail(POLL_TALK_INTERVAL_MS, 404);

    expect(service.owed()).toBe(false);
    nothingFor(POLL_INTERVAL_MS * 5);
  });
});
