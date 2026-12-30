// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HEARD_SEGMENT_MARK } from '../../constants/heard.constants';
import { MessageSegmentKind } from '../../constants/run.constants';

export interface MessageSegment {
  kind: MessageSegmentKind;
  text: string;
  [HEARD_SEGMENT_MARK]?: boolean;
}
