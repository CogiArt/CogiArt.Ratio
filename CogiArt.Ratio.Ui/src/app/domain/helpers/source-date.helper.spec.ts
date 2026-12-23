// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { formatSourceDate } from './source-date.helper';

describe('formatSourceDate', () => {
  const now = new Date(2026, 11, 24);

  it.each([
    ['2026-12-23', 'de', '23.12.'],
    ['2026-12-23', 'en', '12/23'],
    ['2025-01-02', 'de', '02.01.2025'],
  ])('writes %s in %s as %s', (value, language, shown) => {
    expect(formatSourceDate(value, language, now)).toBe(shown);
  });
});
