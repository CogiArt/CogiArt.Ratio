// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The values of the weekly reading (long turns) as the UI uses them: the route segments below the memory routes, the turns of a guess
 * with their question and label keys, the outcomes of a reading with their words, the longest matter and the months of the year.
 */
export type GuessTurn = 'Quarter' | 'HalfYear' | 'Year' | 'Longer';
export type ReadingOutcome = 'Running' | 'Completed' | 'Failed' | 'Cancelled' | 'Interrupted';

export const LONG_TURNS_SEGMENT = 'long-turns';
export const ON_SEGMENT = 'on';
export const OFF_SEGMENT = 'off';
export const GUESSES_SEGMENT = 'guesses';
export const YES_SEGMENT = 'yes';
export const NO_SEGMENT = 'no';
export const GUESS_MATTER_MAX_CHARS = 200;
export const MONTHS: readonly number[] = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12];

export const GUESS_TURN_KEYS: Readonly<Record<GuessTurn, { label: string; question: string }>> = {
  Quarter: { label: 'ratio.memory.guesses.turn.quarter', question: 'ratio.memory.guesses.question.quarter' },
  HalfYear: { label: 'ratio.memory.guesses.turn.half-year', question: 'ratio.memory.guesses.question.half-year' },
  Year: { label: 'ratio.memory.guesses.turn.year', question: 'ratio.memory.guesses.question.year' },
  Longer: { label: 'ratio.memory.guesses.turn.longer', question: 'ratio.memory.guesses.question.longer' },
};

export const READING_OUTCOME_KEYS: Readonly<Record<ReadingOutcome, string>> = {
  Running: 'ratio.memory.weekly.outcome.running',
  Completed: 'ratio.memory.weekly.outcome.completed',
  Failed: 'ratio.memory.weekly.outcome.failed',
  Cancelled: 'ratio.memory.weekly.outcome.cancelled',
  Interrupted: 'ratio.memory.weekly.outcome.interrupted',
};

export const FAILED_OUTCOMES: readonly ReadingOutcome[] = ['Failed', 'Interrupted'];
export const GUESS_KEYWORDS_INVALID_KEY = 'ratio.memory.guesses.keywords-invalid';
export const GUESS_TEXT_INVALID_KEY = 'ratio.memory.guesses.text-invalid';
