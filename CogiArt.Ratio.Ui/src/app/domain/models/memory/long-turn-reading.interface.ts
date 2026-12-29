// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ReadingOutcome } from '../../constants/long-turn.constants';

export interface LongTurnReading {
  startedUtc: string;
  outcome: ReadingOutcome;
  messages: number;
  leftOutByLimit: number;
  named: number;
  stored: number;
}
