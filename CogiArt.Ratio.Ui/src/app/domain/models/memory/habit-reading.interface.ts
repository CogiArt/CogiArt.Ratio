// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface HabitReading {
  startedUtc: string;
  completed: boolean;
  running: boolean;
  messages: number;
  leftOut: number;
  named: number;
  notKept: number;
}
