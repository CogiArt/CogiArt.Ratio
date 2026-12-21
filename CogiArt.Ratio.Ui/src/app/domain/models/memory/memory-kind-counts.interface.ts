// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MemoryKind } from '../../constants/memory.constants';

export interface MemoryKindCounts {
  kind: MemoryKind;
  proposed: number;
  kept: number;
  rejected: number;
  expired: number;
}
