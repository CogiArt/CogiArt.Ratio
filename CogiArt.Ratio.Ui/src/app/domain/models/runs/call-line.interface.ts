// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CallLineKind } from '../../constants/run.constants';

export interface CallLine {
  kind: CallLineKind;
  app: string;
  afterMessage: number;
}
