// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ConnectionNotice } from './connection-notice.interface';

export interface Readiness {
  readonly notices: ConnectionNotice[];
}
