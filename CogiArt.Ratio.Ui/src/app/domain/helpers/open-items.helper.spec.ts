// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isOverdue } from './open-items.helper';

describe('isOverdue', () => {
  const today = new Date(2027, 0, 5, 23, 59);

  it('counts only a day before today', () => {
    expect(isOverdue('2027-01-04', today)).toBe(true);
    expect(isOverdue('2027-01-05', today)).toBe(false);
    expect(isOverdue('2027-01-06', today)).toBe(false);
    expect(isOverdue(null, today)).toBe(false);
  });
});
