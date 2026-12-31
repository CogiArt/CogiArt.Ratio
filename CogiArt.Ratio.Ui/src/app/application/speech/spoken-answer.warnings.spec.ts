// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { DataSpeechService, SpeechOutputController, SpeechPlaybackQueueService } from '@cogiart/common/speech';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { conversationChannelProvider, fakeConversationChannel } from '../../testing/conversation-channel.testing';
import { ratioTestProviders } from '../../testing/ratio-test-providers.testing';
import { answeredRun, CARD_A, CARD_B, RUN_A, waitingRun, workingRun } from '../../testing/run-fixtures.testing';
import { officialWarning, warningLine } from '../../testing/warning-fixtures.testing';
import { POLL_INTERVAL_MS } from '../../domain/constants/run.constants';
import { RunView } from '../../domain/models/runs/run-view.interface';
import { SpokenAnswerService } from './spoken-answer.service';

const URL = `/api/runs/${RUN_A}?after=0`;
const FOUND = 'There are 2 warnings.';
const SNOW = 'Heavy snowfall, level 3.';
const STORM = 'Storm, level 4.';
const ON_SCREEN = 'The official text is on the screen.';
const WARNINGS = [FOUND, SNOW, STORM, ON_SCREEN].join(' ');
const ANSWER = 'All done.';

/**
 * Plays nothing: a piece (the voice joins short sentences) counts as heard only when the spec lets it end, and a stop drops the one that
 * plays and all that wait.
 */
function fakePlayback() {
  const playing = signal(false);
  const pending = signal(0);
  const synthesised: string[] = [];
  const heard: string[] = [];
  let current: string | undefined;
  let waiting: string[] = [];
  let idle: (() => void) | null = null;
  const sync = (): void => {
    playing.set(current !== undefined);
    pending.set(waiting.length);
  };
  return {
    synthesised,
    heard,
    current: () => current,
    endPiece: (): void => {
      if (current !== undefined) heard.push(current);
      current = waiting.shift();
      sync();
      if (current === undefined) idle?.();
    },
    queue: {
      playing,
      pending,
      dropped: signal(0),
      keepOpen: () => undefined,
      onIdle: (handler: (() => void) | null) => (idle = handler),
      prime: () => true,
      primeRunning: () => Promise.resolve(true),
      enqueue: () => {
        const sentence = synthesised[synthesised.length - 1];
        if (current === undefined) current = sentence;
        else waiting.push(sentence);
        sync();
        return Promise.resolve();
      },
      stop: () => {
        current = undefined;
        waiting = [];
        sync();
      },
    },
  };
}

describe('SpokenAnswerService with the real voice of CogiArt.Common: official warnings', () => {
  let playback: ReturnType<typeof fakePlayback>;
  let channel: ReturnType<typeof fakeConversationChannel>;
  let service: SpokenAnswerService;
  let http: HttpTestingController;

  const calls = [
    warningLine('WarningsFound', [
      officialWarning(),
      officialWarning({ level: 4, texts: { en: { event: 'Storm', description: 'Line one' } } }),
    ]),
  ];
  const settle = async (): Promise<void> => {
    await vi.advanceTimersByTimeAsync(0);
    TestBed.tick();
  };
  const poll = async (run: RunView): Promise<void> => {
    await vi.advanceTimersByTimeAsync(POLL_INTERVAL_MS);
    http.expectOne(URL).flush(run);
    await settle();
  };
  const endPiece = async (): Promise<void> => {
    playback.endPiece();
    await settle();
  };
  const hearToTheEnd = async (): Promise<void> => {
    for (let pieces = 0; pieces < 30 && playback.current() !== undefined; pieces++) await endPiece();
  };
  const heard = (): string => playback.heard.join(' ');

  beforeEach(async () => {
    vi.useFakeTimers();
    playback = fakePlayback();
    channel = fakeConversationChannel();
    const api = {
      voiceStatus: () => of({ ready: true, spokenReplies: true, reason: null }),
      synthesize: (sentence: string) => {
        playback.synthesised.push(sentence);
        return of(new ArrayBuffer(1));
      },
    };
    TestBed.configureTestingModule({
      providers: [
        ...ratioTestProviders(),
        SpokenAnswerService,
        { provide: DataSpeechService, useValue: api },
        { provide: SpeechPlaybackQueueService, useValue: playback.queue },
        conversationChannelProvider(channel),
      ],
    });
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', {
      'ratio.voice.warnings-found-many': FOUND,
      'ratio.voice.warning-level': '{{event}}, level {{level}}.',
      'ratio.voice.warnings-on-screen': ON_SCREEN,
      'ratio.voice.waiting': 'A confirmation waits.',
      'ratio.voice.waiting-call': 'A call waits.',
      'ratio.voice.decide-on-screen': 'Decide on the screen.',
      'ratio.voice.foreign': 'Not your own words.',
    });
    translate.use('en');
    TestBed.inject(SpeechOutputController).refresh();
    service = TestBed.inject(SpokenAnswerService);
    http = TestBed.inject(HttpTestingController);
    await settle();

    service.prepare();
    service.follow(RUN_A);
    await poll({ ...waitingRun(RUN_A, 1, CARD_A), calls });
    await endPiece();
    expect(heard()).toContain(FOUND);
    expect(heard()).not.toContain(STORM);
    expect(playback.current()).toBeDefined();
  });

  afterEach(() => {
    service.silence();
    vi.useRealTimers();
    http.verify();
  });

  it('goes on reading the warnings when only the card is settled', async () => {
    channel.cardSettled.next();
    await poll({ ...workingRun(RUN_A, 1), calls });
    await hearToTheEnd();

    expect(heard()).toContain(WARNINGS);
  });

  it('reads the warnings to the end when the next card comes while they are read', async () => {
    channel.cardSettled.next();
    await poll({ ...waitingRun(RUN_A, 1, CARD_B), calls });
    await hearToTheEnd();

    expect(heard()).toContain(WARNINGS);
  });

  it('reads the warnings to the end when the answer comes while they are read, and then the answer', async () => {
    channel.cardSettled.next();
    await poll({ ...answeredRun(RUN_A, 1, ANSWER), calls });
    await hearToTheEnd();

    expect(heard()).toContain(WARNINGS);
    expect(heard().endsWith(ANSWER)).toBe(true);
  });

  it('stays silent after a stop of the owner', async () => {
    service.silence();
    await settle();
    await hearToTheEnd();

    expect(playback.current()).toBeUndefined();
    expect(heard()).not.toContain(STORM);
    await vi.advanceTimersByTimeAsync(POLL_INTERVAL_MS * 3);
    http.expectNone(URL);
  });
});
