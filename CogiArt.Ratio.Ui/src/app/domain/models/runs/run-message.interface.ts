// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MessageSegment } from './message-segment.interface';
import { RunMessageRole } from '../../constants/run.constants';

export interface RunMessage {
  role: RunMessageRole;
  text: string;
  segments: MessageSegment[];
}
