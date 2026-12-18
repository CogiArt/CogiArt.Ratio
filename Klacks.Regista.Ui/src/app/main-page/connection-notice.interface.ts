// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ConnectionNoticeKind } from './run.constants';

export interface ConnectionNotice {
  kind: ConnectionNoticeKind;
  app: string;
}
