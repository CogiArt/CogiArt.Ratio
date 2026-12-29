// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ReadableNames } from '../runs/readable-names.type';
import { OpenItemSourceState } from './open-item-source-state.interface';
import { OpenItem } from './open-item.interface';

export interface OpenItems {
  readonly open: readonly OpenItem[];
  readonly ended: readonly OpenItem[];
  readonly sources: readonly OpenItemSourceState[];
  readonly names: ReadableNames | null;
  readonly finishedCount: number;
  readonly finishedByOwnerCount: number;
  readonly shownDays: number;
}
