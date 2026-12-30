// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the spoken conversation: no file that takes part in the mode names a way to decide a confirmation card, so a heard word
 * can never confirm or decline one, and the two hosts send nothing but a heard segment.
 */
import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';

const UI_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
const MODE_FILES: readonly string[] = [
  'src/app/application/speech/conversation-host-relay.service.ts',
  'src/app/application/speech/conversation-presence.service.ts',
  'src/app/application/speech/conversation-notice.service.ts',
  'src/app/application/speech/other-speaking.service.ts',
  'src/app/application/speech/spoken-answer.service.ts',
  'src/app/application/runs/conversation-run-watch.service.ts',
  'src/app/presentation/shared/conversation-control/conversation-control.component.ts',
  'src/app/presentation/shared/conversation-control/conversation-control.component.html',
  'src/app/presentation/shared/conversation-notice/conversation-notice.component.ts',
  'src/app/presentation/shared/conversation-notice/conversation-notice.component.html',
  'src/app/presentation/shared/request-composer/request-composer.component.ts',
  'src/app/presentation/shared/request-composer/request-composer.component.html',
  'src/app/presentation/bar/bar-page.component.ts',
  'src/app/presentation/workplace/main/main-page.component.ts',
];
const DECIDING = /\.decide\(|\b(ConfirmationDecision|APPROVE|DECLINE)\b|\/confirmations/;

describe('the spoken conversation never decides a confirmation', () => {
  it('has no way to decide in any file of the mode', () => {
    const offenders = MODE_FILES.filter((path) => DECIDING.test(readFileSync(join(UI_ROOT, path), 'utf8')));

    expect(offenders).toEqual([]);
  });

  it('recognises what it guards against', () => {
    expect(DECIDING.test('this.conversation.decide(run, pending, decline)')).toBe(true);
    expect(DECIDING.test('`${RUNS_PATH}/${id}/confirmations/${card}`')).toBe(true);
    expect(DECIDING.test('APPROVE')).toBe(true);
  });
});
