// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CallNoticeKind } from '../../constants/run.constants';

export interface CallNotice {
  kind: CallNoticeKind;
  app: string;
  tool: string;
  jobId?: string | null;
}
