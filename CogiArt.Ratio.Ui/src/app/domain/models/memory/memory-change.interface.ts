// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MemoryKind } from '../../constants/memory.constants';
import { RequestSegmentKind } from '../../constants/run.constants';

export interface MemoryChange {
  kind?: MemoryKind;
  keywords?: string[];
  textKind?: RequestSegmentKind;
  keepBoth?: boolean;
}
