// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { LongTurnState } from '../memory/long-turn-state.interface';
import { PromiseHint } from './promise-hint.interface';
import { PromiseLine } from './promise-line.interface';

export interface PromiseState {
  readonly enabled: boolean;
  readonly sinceUtc: string | null;
  readonly receiver: LongTurnState['receiver'];
  readonly measuredModel: string;
  readonly timeZone: string;
  readonly lastRoundUtc: string | null;
  readonly notKept: number;
  readonly unanswered: number;
  readonly leftForNextDay: number;
  readonly hint: PromiseHint | null;
  readonly halted: boolean;
  readonly lines: readonly PromiseLine[];
  readonly offersEnabled: boolean;
  readonly offerHint: PromiseHint | null;
  readonly offersHalted: boolean;
}
