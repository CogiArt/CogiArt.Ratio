// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { DataSpeechService, SpeechHeard, SpeechOutputController, SpeechPlaybackQueueService } from '@cogiart/common/speech';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { conversationChannelProvider, fakeConversationChannel } from '../../testing/conversation-channel.testing';
import { ratioTestProviders } from '../../testing/ratio-test-providers.testing';
import { answeredRun, RUN_A, RUN_B } from '../../testing/run-fixtures.testing';
import { warningLine } from '../../testing/warning-fixtures.testing';
import { UnheardWarningsService } from './unheard-warnings.service';

const FAILED = 'The warnings could not be read.';
const RECORDER = '11111111-1111-4111-8111-111111111111';

describe('UnheardWarningsService in a window that only shows the conversation', () => {
  const run = { ...answeredRun(RUN_A, 1, 'All done.'), calls: [warningLine('WarningsFailed')] };
  let channel: ReturnType<typeof fakeConversationChannel> & { askListening: boolean };
  let service: UnheardWarningsService;
  let voice: SpeechOutputController;
  let synthesised: string[];
  let end: ((heard: SpeechHeard) => void) | undefined;
  let status: { ready: boolean; spokenReplies: boolean; reason: null };
  const voiceStatus = vi.fn(() => of(status));

  const settle = async (): Promise<void> => {
    await Promise.resolve();
    await Promise.resolve();
    TestBed.tick();
  };

  beforeEach(() => {
    const fake = fakeConversationChannel();
    channel = { ...fake, askListening: false };
    fake.askForWarnings.mockImplementation(() => (channel.askListening = fake.warningUnheard.observed && fake.warningPlayed.observed));
    synthesised = [];
    end = undefined;
    status = { ready: true, spokenReplies: true, reason: null };
    voiceStatus.mockClear();
    const playing = signal(false);
    const queue = {
      playing,
      pending: signal(0),
      dropped: signal(0),
      keepOpen: () => undefined,
      onIdle: () => undefined,
      onBlocked: () => undefined,
      prime: () => true,
      primeRunning: () => Promise.resolve(true),
      enqueue: (_wav: ArrayBuffer, done: (heard: SpeechHeard) => void) => {
        playing.set(true);
        end = (heard) => {
          playing.set(false);
          done(heard);
        };
        return Promise.resolve();
      },
      stop: () => playing.set(false),
    };
    TestBed.configureTestingModule({
      providers: [
        ...ratioTestProviders(),
        conversationChannelProvider(channel),
        { provide: SpeechPlaybackQueueService, useValue: queue },
        {
          provide: DataSpeechService,
          useValue: {
            voiceStatus,
            synthesize: (sentence: string) => {
              synthesised.push(sentence);
              return of(new ArrayBuffer(1));
            },
          },
        },
      ],
    });
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', { 'ratio.call-line.warnings-failed': FAILED });
    translate.use('en');
    voice = TestBed.inject(SpeechOutputController);
    service = TestBed.inject(UnheardWarningsService);
    TestBed.tick();
  });

  it('asks nothing until another window says that a warning was not heard, then whether the voice is ready', () => {
    expect(voiceStatus).not.toHaveBeenCalled();
    expect(service.shown(RUN_A)).toBe(false);

    channel.warningUnheard.next(RUN_A);

    expect(voiceStatus).toHaveBeenCalledTimes(1);
    expect(service.shown(RUN_A)).toBe(true);
    expect(service.shown(RUN_B)).toBe(false);
    expect(service.readable()).toBe(true);
    expect(channel.announceWarningUnheard).not.toHaveBeenCalled();
  });

  it('shows nothing while spoken replies are off, and no button while the voice is not ready', () => {
    status = { ready: true, spokenReplies: false, reason: null };
    channel.warningUnheard.next(RUN_A);
    expect(service.shown(RUN_A)).toBe(false);

    status = { ready: false, spokenReplies: true, reason: null };
    channel.warningUnheard.next(RUN_B);
    expect(service.shown(RUN_A)).toBe(true);
    expect(service.readable()).toBe(false);
  });

  describe('for a window that is opened later', () => {
    it('asks the other windows once, as soon as it listens itself', () => {
      expect(channel.askForWarnings).toHaveBeenCalledTimes(1);
      expect(channel.askListening).toBe(true);
    });

    it('says again which runs have a warning nobody heard', () => {
      channel.warningAsked.next();
      expect(channel.announceWarningUnheard).not.toHaveBeenCalled();

      channel.warningUnheard.next(RUN_A);
      service.missed(RUN_B);
      channel.announceWarningUnheard.mockClear();
      channel.warningAsked.next();

      expect(channel.announceWarningUnheard.mock.calls).toEqual([[RUN_A], [RUN_B]]);
    });

    it('does not say it of a warning that was played meanwhile', () => {
      channel.warningUnheard.next(RUN_A);
      channel.warningPlayed.next(RUN_A);
      channel.warningAsked.next();

      expect(channel.announceWarningUnheard).not.toHaveBeenCalled();
    });

    it.each<[string, () => void]>([
      ['the conversation was cleared', () => channel.cleared.next()],
      ['the owner signed out', () => channel.signedOut.next()],
    ])('says nothing any more once %s', (_name, happens) => {
      channel.warningUnheard.next(RUN_A);
      happens();
      channel.warningAsked.next();

      expect(service.runs().size).toBe(0);
      expect(channel.announceWarningUnheard).not.toHaveBeenCalled();
    });

    it('takes the answer meant for another window without doing anything', () => {
      channel.warningUnheard.next(RUN_A);
      const before = service.runs();
      voiceStatus.mockClear();

      channel.warningUnheard.next(RUN_A);

      expect(service.runs()).toBe(before);
      expect(voiceStatus).not.toHaveBeenCalled();
      expect(synthesised).toEqual([]);
      expect(channel.announceWarningUnheard).not.toHaveBeenCalled();
      expect(channel.askForWarnings).toHaveBeenCalledTimes(1);
    });
  });

  it('forgets the warning when another window has played it', () => {
    channel.warningUnheard.next(RUN_A);
    channel.warningPlayed.next(RUN_A);

    expect(service.shown(RUN_A)).toBe(false);
    expect(channel.announceWarningPlayed).not.toHaveBeenCalled();
  });

  it('reads only the warning in the click itself, tells the other windows, and forgets it once it was played', async () => {
    channel.warningUnheard.next(RUN_A);

    service.toggle(() => run);
    expect(synthesised).toEqual([FAILED]);
    expect(service.reading(RUN_A)).toBe(true);
    TestBed.tick();
    expect(channel.announceSpeaking).toHaveBeenCalledTimes(1);
    expect(service.shown(RUN_A)).toBe(true);

    end?.('played');
    await settle();
    expect(service.shown(RUN_A)).toBe(false);
    expect(channel.announceWarningPlayed).toHaveBeenCalledExactlyOnceWith(RUN_A);
    voice.stop();
    TestBed.tick();
    expect(channel.announceSpeakingEnded).toHaveBeenCalledTimes(1);
  });

  it('keeps the hint when a further warning came to the run while the button read the first', async () => {
    channel.warningUnheard.next(RUN_A);
    let shown = run;
    service.toggle(() => shown);
    shown = { ...run, calls: [...run.calls, warningLine('WarningsNone', [], 2)] };
    end?.('played');
    await settle();

    expect(service.shown(RUN_A)).toBe(true);
    expect(channel.announceWarningPlayed).not.toHaveBeenCalled();
  });

  it('marks no warning again that another window read, only the one that comes after it', async () => {
    const second = { ...run, calls: [...run.calls, warningLine('WarningsNone', [], 2)] };
    const third = { ...second, calls: [...second.calls, warningLine('WarningsFailed', null, 3)] };
    channel.warningUnheard.next(RUN_A);
    service.noteLater(run);
    service.toggle(() => run);
    end?.('played');
    await settle();
    service.noteLater(second);
    expect(channel.announceWarningUnheard).toHaveBeenCalledTimes(1);

    channel.warningPlayed.next(RUN_A);
    service.noteLater({ ...second });
    expect(service.shown(RUN_A)).toBe(false);
    expect(channel.announceWarningUnheard).toHaveBeenCalledTimes(1);

    service.noteLater(third);
    expect(service.shown(RUN_A)).toBe(true);
    expect(channel.announceWarningUnheard).toHaveBeenCalledTimes(2);
  });

  it('still knows what its own button read when another window played the rest', async () => {
    channel.warningUnheard.next(RUN_A);
    service.toggle(() => run);
    end?.('played');
    await settle();
    const read = [...service.readByButton(RUN_A)];
    expect(read).toHaveLength(1);

    channel.warningPlayed.next(RUN_A);

    expect([...service.readByButton(RUN_A)]).toEqual(read);
  });

  it('keeps the hint when the reading was not heard or was stopped by a second click', async () => {
    channel.warningUnheard.next(RUN_A);
    service.toggle(() => run);
    end?.('unheard');
    voice.stop();
    await settle();
    expect(service.shown(RUN_A)).toBe(true);

    service.toggle(() => run);
    service.toggle(() => run);
    await settle();
    expect(service.reading(RUN_A)).toBe(false);
    expect(service.shown(RUN_A)).toBe(true);
    expect(channel.announceWarningPlayed).not.toHaveBeenCalled();
  });

  it.each<[string, boolean, () => void]>([
    ['another window speaks', true, () => channel.speaking.next()],
    ['another window records', true, () => channel.recordingStarted.next(RECORDER)],
    ['the conversation is new', false, () => channel.cleared.next()],
    ['the owner signed out', false, () => channel.signedOut.next()],
    ['the panel was closed', true, () => channel.closed.next()],
  ])('stops its reading when %s (the hint stays: %s)', async (_name, stays, happens) => {
    channel.warningUnheard.next(RUN_A);
    service.toggle(() => run);
    TestBed.tick();

    happens();
    TestBed.tick();
    await settle();

    expect(voice.speaking()).toBe(false);
    expect(channel.announceSpeakingEnded).toHaveBeenCalledTimes(1);
    expect(service.shown(RUN_A)).toBe(stays);
  });

  it('does not stop another reading of this window', () => {
    channel.warningUnheard.next(RUN_A);
    voice.read('other', 'Something else.', { needsSpokenReplies: false, endsWhenAnswerBegins: false });

    channel.closed.next();

    expect(voice.speaking()).toBe(true);
  });

  it('never speaks into an open microphone, in another window or in this one', () => {
    channel.warningUnheard.next(RUN_A);
    channel.recordingStarted.next(RECORDER);
    service.toggle(() => run);
    channel.recordingEnded.next(RECORDER);
    service.watchRecording(() => true);
    service.toggle(() => run);
    expect(synthesised).toEqual([]);

    service.watchRecording(() => false);
    service.toggle(() => run);
    expect(synthesised).toEqual([FAILED]);
  });

  it('tells the other windows that it stopped when the window is closed while it reads', () => {
    channel.warningUnheard.next(RUN_A);
    service.toggle(() => run);
    TestBed.tick();

    window.dispatchEvent(new Event('pagehide'));

    expect(channel.announceSpeakingEnded).toHaveBeenCalledTimes(1);
  });
});
