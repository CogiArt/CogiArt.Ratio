// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ConfirmationDecision } from '../../constants/run.constants';

export interface DecisionTrace {
  afterMessage: number;
  decision: ConfirmationDecision;
  app: string;
  tool: string;
}
