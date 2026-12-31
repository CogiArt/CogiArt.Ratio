// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The words Ratio says aloud, built from a run: first the fixed sentences about official warnings (for found ones also each official
 * event and its level), then the last answer (marked first unless the server says it rests on the owner's own words alone), or the announcement of waiting confirmation cards. The announcement uses only fixed sentences and the app name the owner
 * gave: never the text, arguments, tool name or title of a call, and never a sentence of the model.
 * @param run - The run as the API answers it
 * @param cards - The cards that wait and were not announced yet
 * @param translate - Resolves an i18n key in the current language
 * @param language - The language of the page
 */
import { ANSWERED, ASSISTANT_ROLE, CALL_LINE_KEYS, STOPPED } from '../constants/run.constants';
import { SPOKEN_WARNING_KEYS, WARNING_LINES, WARNINGS_FOUND } from '../constants/warnings.constants';
import { CONFIRMATION_TEMPLATE_KEYS } from '../constants/confirm.constants';
import { SPOKEN_KEYS } from '../constants/voice.constants';
import { CallLine } from '../models/runs/call-line.interface';
import { PendingConfirmation } from '../models/runs/pending-confirmation.interface';
import { RunView } from '../models/runs/run-view.interface';
import { lineParams, warningWords } from './official-warnings.helper';

export type Translate = (key: string, params?: Readonly<Record<string, string>>) => string;

const SENTENCE_SEPARATOR = ' ';

function warningSentences(line: CallLine, translate: Translate, language: string): string[] {
  const params = lineParams(line, language, true);
  const warnings = line.kind === WARNINGS_FOUND ? line.warnings?.warnings : undefined;
  if (!warnings) return [translate(CALL_LINE_KEYS[line.kind], params)];

  const found = warnings.length === 1 ? SPOKEN_WARNING_KEYS.foundOne : SPOKEN_WARNING_KEYS.foundMany;
  const events = warnings.map((warning) => {
    const event = warningWords(warning, language).text.event;
    return warning.level === null
      ? translate(SPOKEN_WARNING_KEYS.noLevel, { event })
      : translate(SPOKEN_WARNING_KEYS.level, { event, level: String(warning.level) });
  });
  return [translate(found, params), ...events, translate(SPOKEN_WARNING_KEYS.onScreen)];
}

/** What tells one warnings line from another, so a line that was read aloud is not read again. */
export function warningLineId(line: CallLine): string {
  return [line.kind, line.afterMessage, line.app, line.warnings?.checkedUtc ?? ''].join('|');
}

/** The warnings lines of a run that are not in the set of those already read aloud. */
export function unsaidWarningLines(run: RunView, said: ReadonlySet<string>): CallLine[] {
  return (run.calls ?? []).filter((line) => WARNING_LINES.has(line.kind) && !said.has(warningLineId(line)));
}

export function spokenWarnings(lines: readonly CallLine[], translate: Translate, language: string): string[] {
  return lines.flatMap((line) => warningSentences(line, translate, language));
}

/** A run that stopped without an answer still says how a reading of the warnings ended; a cancelled one says nothing. */
export function endsWithWords(run: RunView): boolean {
  return run.status === ANSWERED || (run.status === STOPPED && run.stopReason !== 'Cancelled');
}

export function spokenAnswer(run: RunView, translate: Translate, language: string, said: ReadonlySet<string> = new Set()): string | null {
  if (!endsWithWords(run)) return null;
  const words = spokenWarnings(unsaidWarningLines(run, said), translate, language);
  const text = run.status === ANSWERED ? [...run.messages].reverse().find((message) => message.role === ASSISTANT_ROLE)?.text.trim() : undefined;
  if (text) words.push(...(run.foreignContent !== false ? [translate(SPOKEN_KEYS.foreign), text] : [text]));
  return words.length > 0 ? words.join(SENTENCE_SEPARATOR) : null;
}

function cardWords(card: PendingConfirmation, translate: Translate): string[] {
  const app = { app: card.connectionName };
  const keys = card.plain ? CONFIRMATION_TEMPLATE_KEYS[card.plain.template] : null;
  const what = keys ? [translate(keys.what, app), translate(keys.effect, app)] : [translate(SPOKEN_KEYS.waitingCall, app)];
  return card.earlierCallMayHaveRun ? [...what, translate(SPOKEN_KEYS.earlierMayHaveRun, app)] : what;
}

export function spokenCards(cards: readonly PendingConfirmation[], translate: Translate): string {
  return [translate(SPOKEN_KEYS.waiting), ...cards.flatMap((card) => cardWords(card, translate)), translate(SPOKEN_KEYS.decideOnScreen)].join(SENTENCE_SEPARATOR);
}
