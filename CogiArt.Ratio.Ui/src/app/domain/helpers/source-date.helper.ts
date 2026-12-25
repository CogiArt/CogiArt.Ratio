// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Writes a date in the owner's language, the same way everywhere (the medium date of that language). A plain day stays that day in
 * every time zone; an instant is shown as the day it is here.
 * @param value - The date as the API normalised it: yyyy-MM-dd or an ISO instant
 * @param language - The language in use, or undefined for the browser's
 */
const DAY_LENGTH = 10;
const UTC = 'UTC';

export function formatSourceDate(value: string, language: string | undefined): string {
  return new Intl.DateTimeFormat(language, { dateStyle: 'medium', ...(value.length === DAY_LENGTH ? { timeZone: UTC } : {}) }).format(new Date(value));
}