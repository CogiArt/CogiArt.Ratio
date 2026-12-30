// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OfficialWarning } from './official-warning.interface';

export interface OfficialWarnings {
  checkedUtc: string;
  timeZone: string;
  warnings: OfficialWarning[];
}
