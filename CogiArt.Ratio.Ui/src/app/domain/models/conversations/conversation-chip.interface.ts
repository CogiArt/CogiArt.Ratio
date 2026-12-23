// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface ConversationChip {
  readonly key: string;
  readonly tone: 'waiting' | 'neutral' | 'done' | 'check';
}
