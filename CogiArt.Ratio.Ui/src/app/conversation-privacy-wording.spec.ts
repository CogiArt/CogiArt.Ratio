// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The privacy text names the time limits of the spoken conversation; they must say the limits CogiArt.Common really has. They stand as
 * words there, because a guard of the API tests reads every digit of that text as one of the memory limits.
 */
import { Conversation } from '@cogiart/common/speech';
import de from '../i18n/de.json';
import en from '../i18n/en.json';
import fr from '../i18n/fr.json';
import it_ from '../i18n/it.json';

const MILLISECONDS_PER_MINUTE = 60_000;
const IDLE = Conversation.IDLE_END_MS / MILLISECONDS_PER_MINUTE;
const LIMIT = Conversation.MAX_DURATION_MS / MILLISECONDS_PER_MINUTE;
const TURN = Conversation.MAX_TURN_MS / MILLISECONDS_PER_MINUTE;
const PRIVACY = 'ai-settings.provider.privacy';
const WRITTEN_LIMITS = { idle: 2, limit: 30, turn: 2 };

describe('the privacy text about the spoken conversation', () => {
  it('was written for these limits', () => {
    expect({ idle: IDLE, limit: LIMIT, turn: TURN }).toEqual(WRITTEN_LIMITS);
  });

  it.each([
    ['de', de, 'zwei Minuten lang', 'nach dreissig Minuten', 'über zwei Minuten'],
    ['en', en, 'for two minutes', 'after thirty minutes', 'longer than two minutes'],
    ['fr', fr, 'pendant deux minutes', 'après trente minutes', 'plus de deux minutes'],
    ['it', it_, 'per due minuti', 'dopo trenta minuti', 'più di due minuti'],
  ] as const)('names the limits of the mode in %s', (_language, catalogue, idle, limit, turn) => {
    const text = (catalogue as Readonly<Record<string, string>>)[PRIVACY];

    expect(text).toContain(idle);
    expect(text).toContain(limit);
    expect(text).toContain(turn);
  });
});
