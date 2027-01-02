// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PageWish } from '../runs/page-wish.interface';

export interface WishedPage {
  readonly runId: string;
  readonly wish: PageWish;
}
