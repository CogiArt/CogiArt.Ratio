// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** A date or a calendar day as day, month and year in the language of the page. */
export function formatDay(value: string, language: string): string {
  const day = value.includes('T') ? new Date(value) : new Date(`${value}T00:00:00`);
  return new Intl.DateTimeFormat(language, { day: '2-digit', month: '2-digit', year: 'numeric' }).format(day);
}
