// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CardSources } from './card-sources.interface';
import { ConfirmationPlain } from './confirmation-plain.interface';

export interface PendingConfirmation {
  id: string;
  connectionName: string;
  toolName: string;
  title: string | null;
  arguments: string;
  expiresUtc: string;
  earlierCallMayHaveRun: boolean;
  reason?: string;
  reads?: boolean;
  plain?: ConfirmationPlain | null;
  sources?: CardSources | null;
  allowedInFrame?: boolean;
}
