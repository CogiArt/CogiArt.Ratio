// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MemoryDose } from '../../constants/memory.constants';

export interface MemoryDoseCounts {
  dose: MemoryDose;
  min: number;
  max: number | null;
  proposed: number;
  kept: number;
  rejected: number;
  expired: number;
}
