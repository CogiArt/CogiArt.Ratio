// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Writes the date of a source in the owner's language: day and month, with the year when it is not this year. A plain day stays
 * that day in every time zone; an instant is shown as the day it is here.
 * @param value - The date as the API normalised it: yyyy-MM-dd or an ISO instant
 * @param language - The language in use, or undefined for the browser's
 * @param now - The current time, for the year
 */
const DAY_LENGTH = 10;
const UTC = 'UTC';

export function formatSourceDate(value: string, language: string | undefined, now: Date): string {
  const day = value.length === DAY_LENGTH;
  const date = new Date(value);
  const year = day ? date.getUTCFullYear() : date.getFullYear();
  return new Intl.DateTimeFormat(language, {
    day: '2-digit',
    month: '2-digit',
    ...(year === now.getFullYear() ? {} : { year: 'numeric' }),
    ...(day ? { timeZone: UTC } : {}),
  }).format(date);
}
