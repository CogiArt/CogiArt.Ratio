// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RequestSegmentKind } from '../../constants/run.constants';

export interface RequestSegment {
  kind: RequestSegmentKind;
  text: string;
}
