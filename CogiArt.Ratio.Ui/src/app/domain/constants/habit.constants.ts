// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The values of the weekly reading for habits as the UI uses them: the route segment below the memory routes, the reasons of a no with
 * their words, and the kinds a habit can be remembered as (a decision is none).
 */
import { MemoryKind } from './memory.constants';

export type HabitRefusal = 'NotRight' | 'NotWanted' | 'TooPrivate';

export const HABITS_SEGMENT = 'habits';
export const HABIT_KINDS: readonly MemoryKind[] = ['Preference', 'Rule', 'Project'];
export const HABIT_REFUSALS: readonly { reason: HabitRefusal; key: string }[] = [
  { reason: 'NotRight', key: 'ratio.memory.habits.no-reason.not-right' },
  { reason: 'NotWanted', key: 'ratio.memory.habits.no-reason.not-wanted' },
  { reason: 'TooPrivate', key: 'ratio.memory.habits.no-reason.too-private' },
];
