// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MemoryKind } from '../../constants/memory.constants';
import { HabitMessage } from './habit-message.interface';

export interface MemoryHabit {
  id: string;
  sentence: string;
  kind: MemoryKind | null;
  keywords: string[];
  foundUtc: string;
  shownUtc: string;
  messages: HabitMessage[];
}
