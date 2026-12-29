// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ConversationOverview } from './conversation-overview.interface';

export interface ConversationList {
  readonly conversations: readonly ConversationOverview[];
  readonly keptDays: number | null;
  readonly recordDays: number;
}
