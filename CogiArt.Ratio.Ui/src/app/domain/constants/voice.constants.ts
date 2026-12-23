// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The voice of Ratio: the i18n keys of its fixed sentences and the key under which a later utterance of a run is read.
 */
export const SPOKEN_KEYS = {
  waiting: 'ratio.voice.waiting',
  waitingCall: 'ratio.voice.waiting-call',
  earlierMayHaveRun: 'ratio.voice.earlier-may-have-run',
  decideOnScreen: 'ratio.voice.decide-on-screen',
  foreign: 'ratio.voice.foreign',
  stop: 'ratio.voice.stop',
} as const;

export const SPOKEN_ANSWER_READ_KEY = 'ratio-spoken-answer';
