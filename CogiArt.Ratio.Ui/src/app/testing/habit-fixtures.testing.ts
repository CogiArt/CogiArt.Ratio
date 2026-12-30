// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Values of the weekly reading for habits for specs, shaped like the API's JSON: the state with the switch off, a finished reading and a
 * shown habit.
 * @param changes - Fields that differ from the default
 */
import { HabitReading } from '../domain/models/memory/habit-reading.interface';
import { HabitState } from '../domain/models/memory/habit-state.interface';
import { MemoryHabit } from '../domain/models/memory/memory-habit.interface';

export const HABIT_ID = '99999999-9999-9999-9999-999999999999';
export const HABITS_URL = '/api/memory/habits';

export function habitState(changes: Partial<HabitState> = {}): HabitState {
  return {
    enabled: false,
    sinceUtc: null,
    stopped: false,
    receiver: { provider: 'Example', model: 'example-model' },
    measuredModel: 'measured-model',
    timeZone: 'Europe/Zurich',
    lastReading: null,
    waiting: 0,
    declined: 0,
    habits: [],
    ...changes,
  };
}

export function habitReading(changes: Partial<HabitReading> = {}): HabitReading {
  return { startedUtc: '2026-12-28T00:40:00Z', completed: true, running: false, messages: 12, leftOut: 0, named: 1, notKept: 0, ...changes };
}

export function memoryHabit(changes: Partial<MemoryHabit> = {}): MemoryHabit {
  return {
    id: HABIT_ID,
    sentence: 'Gewährt normalerweise 5 Prozent.',
    kind: 'Preference',
    keywords: [],
    foundUtc: '2026-12-21T00:40:00Z',
    shownUtc: '2026-12-28T00:40:00Z',
    messages: [1, 2, 3].map((number) => ({
      text: `Kunde ${number} bekommt 5 Prozent.`,
      sentUtc: `2026-12-1${number}T09:00:00Z`,
      conversationId: `conversation-${number}`,
      runId: `run-${number}`,
    })),
    ...changes,
  };
}
