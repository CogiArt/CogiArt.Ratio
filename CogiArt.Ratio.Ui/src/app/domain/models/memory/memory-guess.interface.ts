// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { GuessTurn } from '../../constants/long-turn.constants';

export interface MemoryGuess {
  id: string;
  matter: string;
  turn: GuessTurn;
  foundUtc: string;
  shownUtc: string;
  message: string;
  messageUtc: string;
  conversationId: string;
  runId: string;
}
