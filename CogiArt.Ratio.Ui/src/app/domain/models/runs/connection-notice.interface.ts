// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ConnectionNoticeKind } from '../../constants/run.constants';
import { WaitingTool } from './waiting-tool.interface';

export interface ConnectionNotice {
  kind: ConnectionNoticeKind;
  app: string;
  tools?: WaitingTool[] | null;
  connectionId?: string | null;
}
