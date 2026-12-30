// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

const DAY_MS = 86_400_000;

/** How many calendar days of the owner's screen lie between a moment and now: 0 for today, 1 for yesterday. */
export function calendarDaysSince(moment: Date, now: Date): number {
  const day = (value: Date): number => Date.UTC(value.getFullYear(), value.getMonth(), value.getDate());
  return Math.round((day(now) - day(moment)) / DAY_MS);
}
