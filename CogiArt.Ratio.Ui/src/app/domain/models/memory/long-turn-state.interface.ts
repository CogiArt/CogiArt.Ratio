// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { GuessCounts } from './guess-counts.interface';
import { LongTurnReading } from './long-turn-reading.interface';
import { ReadingReceiver } from './reading-receiver.interface';

export interface LongTurnState {
  enabled: boolean;
  sinceUtc: string | null;
  lastReading: LongTurnReading | null;
  receiver: ReadingReceiver | null;
  counts: GuessCounts;
  timeZone: string;
}
