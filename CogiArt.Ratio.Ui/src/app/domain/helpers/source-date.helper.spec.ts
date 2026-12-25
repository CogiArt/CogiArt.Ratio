// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { formatSourceDate } from './source-date.helper';

describe('formatSourceDate', () => {
  it.each([
    ['2026-12-23', 'de', '23.12.2026'],
    ['2026-12-23', 'en', 'Dec 23, 2026'],
    ['2025-01-02', 'de', '02.01.2025'],
  ])('writes %s in %s as %s', (value, language, shown) => {
    expect(formatSourceDate(value, language)).toBe(shown);
  });
});