// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CallLineKind } from '../domain/constants/run.constants';
import { CallLine } from '../domain/models/runs/call-line.interface';
import { OfficialWarning } from '../domain/models/runs/official-warning.interface';

export const WARNING_DESCRIPTION = 'Line one\n<img src=x onerror=alert(1)> **bold**';

export const officialWarning = (changes: Partial<OfficialWarning> = {}): OfficialWarning => ({
  sentUtc: '2026-12-30T10:00:00+00:00',
  onsetUtc: '2026-12-30T23:00:00+00:00',
  expiresUtc: '2027-01-02T23:00:00+00:00',
  possible: true,
  level: 3,
  colour: 'orange',
  region: 'Erfundental',
  altitudeM: 1200,
  ceilingM: null,
  texts: {
    de: { event: 'Starker Schneefall', description: WARNING_DESCRIPTION },
    en: { event: 'Heavy snowfall', description: 'Line one' },
  },
  ...changes,
});

export const warningLine = (kind: CallLineKind, warnings: OfficialWarning[] | null = null, afterMessage = 1): CallLine => ({
  kind,
  app: 'Visus',
  afterMessage,
  warnings: warnings === null ? null : { checkedUtc: '2026-12-30T18:11:00+00:00', timeZone: 'Europe/Zurich', warnings },
});
