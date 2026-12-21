// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface PendingConfirmation {
  id: string;
  connectionName: string;
  toolName: string;
  title: string | null;
  arguments: string;
  expiresUtc: string;
  earlierCallMayHaveRun: boolean;
}
