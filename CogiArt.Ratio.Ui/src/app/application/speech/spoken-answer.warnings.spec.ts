// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { KC_BACKGROUND_REQUEST } from '@cogiart/common/core';
import { DataSpeechService, SpeechHeard, SpeechOutputController, SpeechPlaybackQueueService } from '@cogiart/common/speech';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { conversationChannelProvider, fakeConversationChannel } from '../../testing/conversation-channel.testing';
import { ratioTestProviders } from '../../testing/ratio-test-providers.testing';
import { answeredRun, CARD_A, CARD_B, RUN_A, RUN_B, waitingRun, workingRun } from '../../testing/run-fixtures.testing';
import { officialWarning, warningLine } from '../../testing/warning-fixtures.testing';
import { POLL_INTERVAL_MS } from '../../domain/constants/run.constants';
import { RunView } from '../../domain/models/runs/run-view.interface';
import { SpokenAnswerService } from './spoken-answer.service';
import { UnheardWarningsService } from './unheard-warnings.service';

const URL = `/api/runs/${RUN_A}?after=0`;
const FOUND = 'There are 2 warnings.';
const SNOW = 'Heavy snowfall, level 3.';
const STORM = 'Storm, level 4.';
const ON_SCREEN = 'The official text is on the screen.';
const WARNINGS = [FOUND, SNOW, STORM, ON_SCREEN].join(' ');
const ANSWER = 'All done.';

interface Piece {
  readonly sentence: string;
  readonly done?: (heard: SpeechHeard) => void;
}

/**
 * Plays nothing: a piece (the voice joins short sentences) counts as heard only when the spec lets it end, and a stop drops the one that
 * plays and all that wait.
 */
function fakePlayback() {
  const playing = signal(false);
  const pending = signal(0);
  const synthesised: string[] = [];
  const heard: string[] = [];
  let current: Piece | undefined;
  let waiting: Piece[] = [];
  let blocked: (() => void) | null = null;
  let idle: (() => void) | null = null;
  let opening: Promise<boolean> = Promise.resolve(true);
  const sync = (): void => {
    playing.set(current !== undefined);
    pending.set(waiting.length);
  };
  return {
    synthesised,
    heard,
    current: () => current?.sentence,
    /** The browser keeps the audio closed: nothing that was handed over is ever heard. */
    block: (): void => {
      const open = [current, ...waiting];
      open.forEach((piece) => piece?.done?.('unheard'));
      blocked?.();
    },
    openWith: (answer: Promise<boolean>) => (opening = answer),
    endPiece: (): void => {
      const ended = current;
      if (ended !== undefined) heard.push(ended.sentence);
      current = waiting.shift();
      sync();
      ended?.done?.('played');
      if (current === undefined) idle?.();
    },
    queue: {
      playing,
      pending,
      dropped: signal(0),
      keepOpen: () => undefined,
      onIdle: (handler: (() => void) | null) => (idle = handler),
      onBlocked: (handler: (() => void) | null) => (blocked = handler),
      prime: () => true,
      primeRunning: () => opening,
      enqueue: (_wav: ArrayBuffer, done?: Piece['done']) => {
        const piece: Piece = { sentence: synthesised[synthesised.length - 1], done };
        if (current === undefined) current = piece;
        else waiting.push(piece);
        sync();
        return Promise.resolve();
      },
      stop: () => {
        const dropped = [current, ...waiting];
        current = undefined;
        waiting = [];
        sync();
        dropped.forEach((piece) => piece?.done?.('stopped'));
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

  });

  const warningIsRead = async (): Promise<void> => {
    service.prepare();
    service.follow(RUN_A);
    await poll({ ...waitingRun(RUN_A, 1, CARD_A), calls });
    await endPiece();
    expect(heard()).toContain(FOUND);
    expect(heard()).not.toContain(STORM);
    expect(playback.current()).toBeDefined();
  };

  afterEach(() => {
    service.silence();
    vi.useRealTimers();
    http.verify();
  });

  it('goes on reading the warnings when only the card is settled', async () => {
    await warningIsRead();
    channel.cardSettled.next();
    await poll({ ...workingRun(RUN_A, 1), calls });
    await hearToTheEnd();

    expect(heard()).toContain(WARNINGS);
  });

  it('reads the warnings to the end when the next card comes while they are read', async () => {
    await warningIsRead();
    channel.cardSettled.next();
    await poll({ ...waitingRun(RUN_A, 1, CARD_B), calls });
    await hearToTheEnd();

    expect(heard()).toContain(WARNINGS);
  });

  it('reads the warnings to the end when the answer comes while they are read, and then the answer', async () => {
    await warningIsRead();
    channel.cardSettled.next();
    await poll({ ...answeredRun(RUN_A, 1, ANSWER), calls });
    await hearToTheEnd();

    expect(heard()).toContain(WARNINGS);
    expect(heard().endsWith(ANSWER)).toBe(true);
  });

  it('reads the warnings to the end when the next card, said after them, is settled as well', async () => {
    await warningIsRead();
    channel.cardSettled.next();
    await poll({ ...waitingRun(RUN_A, 1, CARD_B), calls });
    channel.cardSettled.next();
    await poll({ ...answeredRun(RUN_A, 1, ANSWER), calls });
    await hearToTheEnd();

    expect(heard()).toContain(WARNINGS);
    expect(heard().endsWith(ANSWER)).toBe(true);
  });

  it.each([true, false])('keeps the warnings and the next card together while the voice is still starting (the browser allows it: %s)', async (allowed) => {
    let open: (running: boolean) => void = () => undefined;
    playback.openWith(new Promise<boolean>((resolve) => (open = resolve)));
    service.prepare();
    service.conversationBegins();
    service.follow(RUN_A);
    await poll({ ...waitingRun(RUN_A, 1, CARD_A), calls });
    channel.cardSettled.next();
    await poll({ ...answeredRun(RUN_A, 1, ANSWER), calls });
    expect(playback.synthesised).toEqual([]);
    expect(service.owed()).toBe(true);

    open(allowed);
    await settle();
    await hearToTheEnd();
    await vi.advanceTimersByTimeAsync(60_000);

    expect(service.owed()).toBe(false);
    if (allowed) {
      expect(heard()).toContain(WARNINGS);
      expect(heard().endsWith(ANSWER)).toBe(true);
    } else {
      expect(playback.synthesised).toEqual([]);
    }
  });

  describe('that nobody heard', () => {
    let unheard: UnheardWarningsService;
    beforeEach(() => (unheard = TestBed.inject(UnheardWarningsService)));

    const sendAndWait = async (): Promise<void> => {
      service.prepare();
      service.follow(RUN_A);
      await poll({ ...waitingRun(RUN_A, 1, CARD_A), calls });
    };

    it('are marked when the audio stays closed, and the later answer reads them as well', async () => {
      await sendAndWait();
      playback.block();
      await settle();

      expect(unheard.runs().has(RUN_A)).toBe(true);
      expect(channel.announceWarningUnheard).toHaveBeenCalledExactlyOnceWith(RUN_A);
      await poll({ ...answeredRun(RUN_A, 1, ANSWER), calls });
      expect(unheard.runs().has(RUN_A)).toBe(true);
      await hearToTheEnd();

      expect(heard()).toBe(`${WARNINGS} ${ANSWER}`);
      expect(unheard.runs().has(RUN_A)).toBe(false);
      expect(channel.announceWarningPlayed).toHaveBeenCalledExactlyOnceWith(RUN_A);
    });

    it('are marked when they stand in the answer and the audio stays closed', async () => {
      service.prepare();
      service.follow(RUN_A);
      await poll({ ...answeredRun(RUN_A, 1, ANSWER), calls });
      playback.block();
      await settle();

      expect(unheard.runs().has(RUN_A)).toBe(true);
      expect(service.owed()).toBe(false);
    });

    it('are not marked when the warnings were read and only the answer after them was cut off', async () => {
      service.prepare();
      service.follow(RUN_A);
      await poll({ ...answeredRun(RUN_A, 1, ANSWER), calls });
      while (playback.current() !== undefined && !playback.current()?.includes(ANSWER)) await endPiece();
      playback.block();
      await settle();

      expect(heard()).toBe(WARNINGS);
      expect(unheard.runs().size).toBe(0);
    });

    it('are neither marked nor counted as read when the person stops the voice', async () => {
      await sendAndWait();
      TestBed.inject(SpeechOutputController).stop();
      service.stoppedByPerson();
      await settle();

      expect(unheard.runs().size).toBe(0);
      expect(channel.announceWarningUnheard).not.toHaveBeenCalled();
      await poll({ ...answeredRun(RUN_A, 1, ANSWER), calls });
      await hearToTheEnd();
      expect(heard()).toBe(`${WARNINGS} ${ANSWER}`);
    });

    it.each<[string, () => void]>([
      ['a stop of the person', () => service.silenceByPerson()],
      ['the next question', () => service.prepare()],
      ['a recording in another window', () => channel.recordingStarted.next('11111111-1111-4111-8111-111111111111')],
      ['a new conversation', () => channel.cleared.next()],
      ['a sign-out', () => channel.signedOut.next()],
      [
        'a recording that begins here, which stops the voice itself',
        () => {
          service.watchRecording(() => true);
          TestBed.inject(SpeechOutputController).stop();
        },
      ],
    ])('are not marked after %s', async (_name, end) => {
      await warningIsRead();
      end();
      await settle();

      expect(unheard.runs().size).toBe(0);
    });

    it.each<[string, () => void]>([
      ['another window speaks', () => channel.speaking.next()],
      ['the panel is closed', () => channel.closed.next()],
      ['the page leaves the conversation', () => service.leave()],
      ['the voice stops because the app is no longer in front', () => TestBed.inject(SpeechOutputController).stop()],
      ['the warning of another run is read by its button', () => unheard.toggle(() => ({ ...answeredRun(RUN_B, 1, ANSWER), calls }))],
    ])('are marked when %s while they are read', async (_name, end) => {
      await warningIsRead();
      end();
      await settle();

      expect(unheard.runs().has(RUN_A)).toBe(true);
      expect(channel.announceWarningUnheard).toHaveBeenCalledExactlyOnceWith(RUN_A);
    });

    describe('once the page was left', () => {
      const answer = { ...answeredRun(RUN_A, 1, ANSWER), calls };
      const nothingMore = async (): Promise<void> => {
        await vi.advanceTimersByTimeAsync(POLL_INTERVAL_MS * 3);
        http.expectNone(URL);
      };

      it('are marked once and never said when they come later', async () => {
        service.prepare();
        service.follow(RUN_A);
        await poll(workingRun(RUN_A, 1));
        service.leave();
        expect(service.owed()).toBe(false);
        await poll({ ...waitingRun(RUN_A, 1, CARD_A), calls });
        await poll(answer);

        expect(playback.synthesised).toEqual([]);
        expect(unheard.runs().has(RUN_A)).toBe(true);
        expect(channel.announceWarningUnheard).toHaveBeenCalledExactlyOnceWith(RUN_A);
        await nothingMore();
      });

      it('are marked when the request was accepted only afterwards', async () => {
        service.prepare();
        service.leave();
        service.follow(RUN_A);
        await poll(answer);

        expect(playback.synthesised).toEqual([]);
        expect(unheard.runs().has(RUN_A)).toBe(true);
      });

      it('are not marked when they were heard before', async () => {
        await sendAndWait();
        await hearToTheEnd();
        service.leave();
        await poll(answer);

        expect(unheard.runs().size).toBe(0);
      });

      it('stop being read and are not read again', async () => {
        await warningIsRead();
        service.leave();
        await settle();
        expect(playback.current()).toBeUndefined();
        const before = playback.synthesised.length;
        await poll(answer);

        expect(playback.synthesised).toHaveLength(before);
        expect(heard()).not.toContain(STORM);
      });

      it.each<[string, () => void]>([
        ['another window speaks', () => channel.speaking.next()],
        ['the panel is closed', () => channel.closed.next()],
      ])('are marked once and never said when they come after %s', async (_name, end) => {
        service.prepare();
        service.follow(RUN_A);
        end();
        await poll({ ...waitingRun(RUN_A, 1, CARD_A), calls });
        await poll(answer);

        expect(playback.synthesised).toEqual([]);
        expect(channel.announceWarningUnheard).toHaveBeenCalledExactlyOnceWith(RUN_A);
        await nothingMore();
      });

      it.each<[string, () => void]>([
        ['the page left', () => service.leave()],
        ['another window began to speak', () => channel.speaking.next()],
      ])('are not marked again when another window played the ones cut off as %s', async (_name, end) => {
        await warningIsRead();
        end();
        await settle();
        expect(unheard.runs().has(RUN_A)).toBe(true);
        channel.warningPlayed.next(RUN_A);
        await poll(answer);

        expect(unheard.runs().size).toBe(0);
        expect(channel.announceWarningUnheard).toHaveBeenCalledOnce();
      });

      it('are looked for in the background, which does not count as use', async () => {
        service.prepare();
        service.follow(RUN_A);
        const inBackground = async (): Promise<boolean> => {
          await vi.advanceTimersByTimeAsync(POLL_INTERVAL_MS);
          const asked = http.expectOne(URL);
          asked.flush(waitingRun(RUN_A, 1, CARD_A));
          return asked.request.context.get(KC_BACKGROUND_REQUEST);
        };
        expect(await inBackground()).toBe(false);
        service.leave();
        expect(await inBackground()).toBe(true);
      });

      it('leave alone what the person lets read meanwhile when the run cannot be read any more', async () => {
        service.prepare();
        service.follow(RUN_A);
        service.leave();
        TestBed.inject(SpeechOutputController).read('past', 'An earlier answer.', { needsSpokenReplies: false, endsWhenAnswerBegins: false });
        await settle();
        await vi.advanceTimersByTimeAsync(POLL_INTERVAL_MS);
        http.expectOne(URL).flush('', { status: 404, statusText: 'Not Found' });
        await settle();

        expect(playback.current()).toBe('An earlier answer.');
        await nothingMore();
      });

      it('are not marked again after another window played them', async () => {
        service.prepare();
        service.follow(RUN_A);
        service.leave();
        await poll({ ...waitingRun(RUN_A, 1, CARD_A), calls });
        channel.warningPlayed.next(RUN_A);
        await poll(answer);

        expect(unheard.runs().size).toBe(0);
        expect(channel.announceWarningUnheard).toHaveBeenCalledOnce();
      });

      it('are read again with the next request', async () => {
        service.prepare();
        service.leave();
        await sendAndWait();
        await hearToTheEnd();

        expect(heard()).toContain(WARNINGS);
        expect(unheard.runs().size).toBe(0);
      });

      it('are not marked while the spoken replies are off', async () => {
        service.prepare();
        service.follow(RUN_A);
        service.leave();
        vi.spyOn(TestBed.inject(SpeechOutputController), 'enabled').mockReturnValue(false);
        await poll(answer);

        expect(unheard.runs().size).toBe(0);
      });

      it.each([false, true])('end with a sign-out, and nothing is marked afterwards (they were being read: %s)', async (read) => {
        if (read) await warningIsRead();
        else {
          service.prepare();
          service.follow(RUN_A);
        }
        service.leave();
        channel.signedOut.next();
        await settle();

        await nothingMore();
        expect(unheard.runs().size).toBe(0);
      });

      it('mark nothing when the answer is on its way at the sign-out', async () => {
        service.prepare();
        service.follow(RUN_A);
        service.leave();
        await vi.advanceTimersByTimeAsync(POLL_INTERVAL_MS);
        const asked = http.expectOne(URL);
        channel.signedOut.next();
        await settle();

        expect(asked.cancelled).toBe(true);
        expect(unheard.runs().size).toBe(0);
        await nothingMore();
      });
    });

    describe('of a run still followed when the next request is refused', () => {
      const answer = { ...answeredRun(RUN_A, 1, ANSWER), calls };

      it.each([true, false])('are marked once and never said when they come later (left before: %s)', async (left) => {
        service.prepare();
        service.follow(RUN_A);
        await poll(waitingRun(RUN_A, 1, CARD_A));
        if (left) service.leave();
        await settle();
        const before = playback.synthesised.length;

        service.prepare();
        await vi.advanceTimersByTimeAsync(POLL_INTERVAL_MS * 2);
        http.expectNone(URL);
        service.refused();
        expect(service.owed()).toBe(false);
        await poll(answer);

        expect(playback.synthesised).toHaveLength(before);
        expect(channel.announceWarningUnheard).toHaveBeenCalledExactlyOnceWith(RUN_A);
      });

      it('are not marked when the person cut them off with that request', async () => {
        await warningIsRead();
        service.prepare();
        service.refused();
        await settle();
        await poll(answer);

        expect(unheard.runs().size).toBe(0);
      });

      it('are forgotten with a sign-out while the request is on its way', async () => {
        service.prepare();
        service.follow(RUN_A);
        service.leave();
        service.prepare();
        channel.signedOut.next();
        service.refused();

        await vi.advanceTimersByTimeAsync(POLL_INTERVAL_MS * 3);
        http.expectNone(URL);
      });

      it('are not looked for when that run was over', async () => {
        service.prepare();
        service.follow(RUN_A);
        await poll(answeredRun(RUN_A, 1, ANSWER));
        service.prepare();
        service.refused();

        await vi.advanceTimersByTimeAsync(POLL_INTERVAL_MS * 3);
        http.expectNone(URL);
      });
    });

    it('are marked when the button of another run cuts off the answer that begins with them', async () => {
      service.prepare();
      service.follow(RUN_A);
      await poll({ ...answeredRun(RUN_A, 1, ANSWER), calls });
      unheard.toggle(() => ({ ...answeredRun(RUN_B, 1, ANSWER), calls }));
      await settle();

      expect(unheard.runs().has(RUN_A)).toBe(true);
    });

    it('are marked when the run can no longer be asked for while they are read', async () => {
      await warningIsRead();
      await vi.advanceTimersByTimeAsync(POLL_INTERVAL_MS);
      http.expectOne(URL).flush(null, { status: 404, statusText: 'Not Found' });
      await settle();

      expect(playback.current()).toBeUndefined();
      expect(unheard.runs().has(RUN_A)).toBe(true);
    });

    it('are not covered by an earlier stop of the person', async () => {
      await warningIsRead();
      service.stoppedByPerson();
      await sendAndWait();
      channel.speaking.next();
      await settle();

      expect(unheard.runs().has(RUN_A)).toBe(true);
    });

    describe('while the button reads the first one and the answer brings a second one', () => {
      const LATER = 'The later warnings.';
      const later = warningLine('WarningsFailed', null, 2);
      const secondComes = async (): Promise<void> => {
        const translate = TestBed.inject(TranslateService);
        translate.setTranslation('en', { 'ratio.call-line.warnings-failed': LATER }, true);
        await sendAndWait();
        playback.block();
        await settle();
        unheard.toggle(() => ({ ...waitingRun(RUN_A, 1, CARD_A), calls }));
        await settle();
        await poll({ ...answeredRun(RUN_A, 1, ANSWER), calls: [...calls, later] });
      };

      it('reads the second one, then the answer', async () => {
        await secondComes();
        await hearToTheEnd();

        expect(heard()).toBe(`${WARNINGS} ${LATER} ${ANSWER}`);
        expect(unheard.runs().size).toBe(0);
      });

      it('leaves the run marked when the second one is not heard', async () => {
        await secondComes();
        while (!heard().includes(ON_SCREEN)) await endPiece();
        playback.block();
        await settle();

        expect(heard()).toBe(WARNINGS);
        expect(unheard.runs().has(RUN_A)).toBe(true);
      });
    });

    it('are read once when they were heard before the answer', async () => {
      await sendAndWait();
      await hearToTheEnd();
      await poll({ ...answeredRun(RUN_A, 1, ANSWER), calls });
      await hearToTheEnd();

      expect(heard().split(FOUND)).toHaveLength(2);
      expect(heard().endsWith(ANSWER)).toBe(true);
      expect(unheard.runs().size).toBe(0);
    });

    it('are not read again by the answer when the person had them read by the button meanwhile', async () => {
      const run = { ...waitingRun(RUN_A, 1, CARD_A), calls };
      await sendAndWait();
      playback.block();
      await settle();
      unheard.toggle(() => run);
      await settle();
      await hearToTheEnd();
      expect(heard()).toBe(WARNINGS);
      expect(unheard.runs().size).toBe(0);

      await poll({ ...answeredRun(RUN_A, 1, ANSWER), calls });
      await hearToTheEnd();
      expect(heard()).toBe(`${WARNINGS} ${ANSWER}`);
    });

    it('are said once, then the answer, when the answer comes while the button reads them', async () => {
      await sendAndWait();
      playback.block();
      await settle();
      unheard.toggle(() => ({ ...waitingRun(RUN_A, 1, CARD_A), calls }));
      await settle();
      await poll({ ...answeredRun(RUN_A, 1, ANSWER), calls });
      await hearToTheEnd();

      expect(heard()).toBe(`${WARNINGS} ${ANSWER}`);
      expect(unheard.runs().size).toBe(0);
    });

    it('are marked when another window recorded as they were to be said', async () => {
      channel.recordingStarted.next('11111111-1111-4111-8111-111111111111');
      await sendAndWait();
      expect(playback.synthesised).toEqual([]);
      expect(unheard.runs().has(RUN_A)).toBe(true);

      channel.recordingEnded.next('11111111-1111-4111-8111-111111111111');
      await poll({ ...answeredRun(RUN_A, 1, ANSWER), calls });
      await hearToTheEnd();
      expect(heard()).toBe(`${WARNINGS} ${ANSWER}`);
      expect(unheard.runs().size).toBe(0);
    });
  });

  it('replaces an ordinary announcement by the answer, as before', async () => {
    service.prepare();
    service.follow(RUN_A);
    await poll(waitingRun(RUN_A, 1, CARD_A));
    expect(playback.current()).toBeDefined();
    await poll(answeredRun(RUN_A, 1, ANSWER));
    await hearToTheEnd();

    expect(heard()).not.toContain('A confirmation waits.');
    expect(heard().endsWith(ANSWER)).toBe(true);
  });

  it.each<[string, () => void]>([
    ['a stop of the owner', () => service.silence()],
    ['the next request', () => service.prepare()],
    ['a recording in another window', () => channel.recordingStarted.next('11111111-1111-4111-8111-111111111111')],
    ['a new conversation', () => channel.cleared.next()],
  ])('says neither the rest nor the added words after %s', async (_name, end) => {
    await warningIsRead();
    channel.cardSettled.next();
    await poll({ ...waitingRun(RUN_A, 1, CARD_B), calls });
    end();
    await settle();
    await hearToTheEnd();

    expect(playback.current()).toBeUndefined();
    expect(heard()).not.toContain(STORM);
    expect(heard()).not.toContain('A confirmation waits.');
    await vi.advanceTimersByTimeAsync(POLL_INTERVAL_MS * 3);
    http.expectNone(URL);
  });
});
