// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface HabitMessage {
  text: string;
  sentUtc: string;
  conversationId: string;
  runId: string;
}
