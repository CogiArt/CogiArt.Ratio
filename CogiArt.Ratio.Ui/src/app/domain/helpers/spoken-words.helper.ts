// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The words Ratio says aloud, built from a run: the last answer (marked first unless the server says it rests on the owner's own
 * words alone), or the announcement of waiting confirmation cards. The announcement uses only fixed sentences and the app name the owner
 * gave: never the text, arguments, tool name or title of a call, and never a sentence of the model.
 * @param run - The run as the API answers it
 * @param cards - The cards that wait and were not announced yet
 * @param translate - Resolves an i18n key in the current language
 */
import { ANSWERED, ASSISTANT_ROLE } from '../constants/run.constants';
import { CONFIRMATION_TEMPLATE_KEYS } from '../constants/confirm.constants';
import { SPOKEN_KEYS } from '../constants/voice.constants';
import { PendingConfirmation } from '../models/runs/pending-confirmation.interface';
import { RunView } from '../models/runs/run-view.interface';

export type Translate = (key: string, params?: Readonly<Record<string, string>>) => string;

const SENTENCE_SEPARATOR = ' ';

export function spokenAnswer(run: RunView, translate: Translate): string | null {
  if (run.status !== ANSWERED) return null;
  const text = [...run.messages].reverse().find((message) => message.role === ASSISTANT_ROLE)?.text.trim();
  if (!text) return null;
  return run.foreignContent !== false ? [translate(SPOKEN_KEYS.foreign), text].join(SENTENCE_SEPARATOR) : text;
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
