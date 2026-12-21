// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MessageSegmentKind } from '../../constants/run.constants';

export interface MessageSegment {
  kind: MessageSegmentKind;
  text: string;
}
