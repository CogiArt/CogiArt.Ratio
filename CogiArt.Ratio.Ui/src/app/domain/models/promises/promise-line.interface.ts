// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PromiseEnd } from '../../constants/promise.constants';

export interface PromiseLine {
  readonly id: string;
  readonly matter: string;
  readonly dueOn: string | null;
  readonly saidUtc: string;
  readonly quote: string | null;
  readonly runId: string | null;
  readonly conversationId: string | null;
  readonly kept: boolean;
  readonly end: PromiseEnd | null;
}
