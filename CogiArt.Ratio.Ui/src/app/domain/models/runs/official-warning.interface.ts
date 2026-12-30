// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OfficialWarningText } from './official-warning-text.interface';

export interface OfficialWarning {
  sentUtc: string;
  onsetUtc: string;
  expiresUtc: string;
  possible: boolean;
  level: number | null;
  colour: string | null;
  region: string | null;
  altitudeM: number | null;
  ceilingM: number | null;
  texts: Record<string, OfficialWarningText>;
}
