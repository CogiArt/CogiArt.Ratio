// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How official warnings are told: the time in the zone of the source, the official words in the language of the page (else English,
 * else the first there is, never translated) and what goes into the fixed sentence of a line.
 * @param language - The language of the page
 * @param spoken - The time is read aloud: weekday and time, without an ordinal point that would end a sentence
 */
import { WARNING_FALLBACK_LANGUAGE } from '../constants/warnings.constants';
import { CallLine } from '../models/runs/call-line.interface';
import { OfficialWarningText } from '../models/runs/official-warning-text.interface';
import { OfficialWarning } from '../models/runs/official-warning.interface';

export function warningTime(value: string, timeZone: string, language: string, spoken = false): string {
  const date: Intl.DateTimeFormatOptions = spoken ? { weekday: 'long' } : { day: '2-digit', month: '2-digit' };
  return new Intl.DateTimeFormat(language, { ...date, hour: '2-digit', minute: '2-digit', timeZone }).format(new Date(value));
}

export function warningWords(warning: OfficialWarning, language: string): { language: string; text: OfficialWarningText } {
  const languages = Object.keys(warning.texts);
  const wanted = [language.split('-')[0], WARNING_FALLBACK_LANGUAGE].find((code) => languages.includes(code)) ?? languages[0];
  return { language: wanted, text: warning.texts[wanted] };
}

export function lineParams(line: CallLine, language: string, spoken = false): Readonly<Record<string, string>> {
  const checked = line.warnings;
  return checked
    ? { app: line.app, count: String(checked.warnings.length), time: warningTime(checked.checkedUtc, checked.timeZone, language, spoken) }
    : { app: line.app };
}
