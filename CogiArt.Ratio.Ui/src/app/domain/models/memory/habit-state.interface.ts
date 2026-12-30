// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HabitReading } from './habit-reading.interface';
import { MemoryHabit } from './memory-habit.interface';
import { ReadingReceiver } from './reading-receiver.interface';

export interface HabitState {
  enabled: boolean;
  sinceUtc: string | null;
  stopped: boolean;
  receiver: ReadingReceiver | null;
  measuredModel: string;
  timeZone: string;
  lastReading: HabitReading | null;
  waiting: number;
  declined: number;
  habits: MemoryHabit[];
}
