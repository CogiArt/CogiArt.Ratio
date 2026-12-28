// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RunStatus, RunStopReason } from '../../constants/run.constants';
import { ReadableNames } from '../runs/readable-names.type';

export interface ConversationOverview {
  readonly id: string;
  readonly runIds: readonly string[];
  readonly startedUtc: string;
  readonly current: boolean;
  readonly status: RunStatus;
  readonly stopReason: RunStopReason;
  readonly asksToWrite: boolean;
  readonly waitingApp: string | null;
  readonly decideByUtc: string | null;
  readonly checkApps: readonly string[];
  readonly somethingNotDone: boolean;
  readonly title: string;
  readonly answer: string;
  readonly searchText: string;
  readonly closed: boolean;
  readonly names?: ReadableNames;
}
