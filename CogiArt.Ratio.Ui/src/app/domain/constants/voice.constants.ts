// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The voice of Ratio: the i18n keys of its fixed sentences, the key under which a later utterance of a run is read and how long a
 * recording announced by another window counts when that window never says it ended.
 * @param OTHER_RECORDING_TIMEOUT_MS - The longest a recording lasts (CogiArt.Common) plus a margin for the message
 */
import { SpeechInput } from '@cogiart/common/speech';

const RECORDING_END_MARGIN_SECONDS = 5;
const MILLISECONDS_PER_SECOND = 1000;

export const OTHER_RECORDING_TIMEOUT_MS = (SpeechInput.RECORDING_SECONDS + RECORDING_END_MARGIN_SECONDS) * MILLISECONDS_PER_SECOND;
export const SPOKEN_KEYS = {
  waiting: 'ratio.voice.waiting',
  waitingCall: 'ratio.voice.waiting-call',
  earlierMayHaveRun: 'ratio.voice.earlier-may-have-run',
  decideOnScreen: 'ratio.voice.decide-on-screen',
  foreign: 'ratio.voice.foreign',
  stop: 'ratio.voice.stop',
  readWarning: 'ratio.voice.read-warning',
  warningUnheard: 'ratio.voice.warning-unheard',
} as const;

export const SPOKEN_ANSWER_READ_KEY = 'ratio-spoken-answer';
/** The run id follows it. */
export const UNHEARD_WARNING_READ_KEY = 'ratio-unheard-warning:';
