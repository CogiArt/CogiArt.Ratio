// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** Whether the day of a deadline has passed, by the calendar of the owner's screen: a deadline of today has not. */
export function isOverdue(dueOn: string | null, now: Date): boolean {
  if (dueOn === null) return false;

  const pad = (value: number): string => String(value).padStart(2, '0');
  return dueOn < `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`;
}
