// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RequestSegmentKind } from '../../constants/run.constants';

export interface GuessYes {
  matter: string;
  month?: number;
  textKind: RequestSegmentKind;
}
