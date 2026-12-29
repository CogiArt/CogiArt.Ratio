// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OpenItemReadState, OpenItemSource } from '../../constants/open-items.constants';

export interface OpenItemSourceState {
  readonly source: OpenItemSource;
  readonly state: OpenItemReadState;
  readonly readUtc: string | null;
  readonly hasMore: boolean;
}
