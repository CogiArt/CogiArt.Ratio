// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the voice of Ratio: the code that speaks never names a way to decide a confirmation card, and only the input bar and the
 * main page provide the spoken answer, so no other window reads an answer aloud.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const SPEAKING_FILES: readonly string[] = [
  'src/app/application/speech/spoken-answer.service.ts',
  'src/app/application/speech/unheard-warnings.service.ts',
  'src/app/domain/helpers/spoken-words.helper.ts',
  'src/app/domain/constants/voice.constants.ts',
];
const SENDING_FILES: readonly string[] = [
  'src/app/presentation/shared/request-composer/request-composer.component.ts',
  'src/app/presentation/shared/request-composer/request-composer.component.html',
  'src/app/presentation/bar/bar-page.component.ts',
  'src/app/presentation/bar/bar-page.component.html',
  'src/app/presentation/workplace/main/main-page.component.ts',
];
const PROVIDING_FILES: readonly string[] = [
  'src/app/presentation/bar/bar-page.component.ts',
  'src/app/presentation/workplace/main/main-page.component.ts',
];
const DECIDING = /\.decide\(|\b(ConfirmationDecision|APPROVE|DECLINE)\b|\/confirmations/;
const PROVIDES = /providers:\s*\[[^\]]*\bSpokenAnswerService\b/;

const toPosix = (value: string): string => value.split('\\').join('/');
const isProductionTypeScript = (path: string): boolean => path.endsWith('.ts') && !path.endsWith('.spec.ts') && !path.endsWith('.testing.ts');

describe('the voice of Ratio', () => {
  const files = collectFiles(join(UI_ROOT, 'src'), isProductionTypeScript, BUILD_OUTPUT_FOLDERS).map((file) => ({
    path: toPosix(relative(UI_ROOT, file)),
    source: readFileSync(file, 'utf8'),
  }));

  it('cannot decide a confirmation', () => {
    const speaking = files.filter((file) => SPEAKING_FILES.includes(file.path));

    expect(speaking).toHaveLength(SPEAKING_FILES.length);
    expect(speaking.filter((file) => DECIDING.test(file.source)).map((file) => file.path)).toEqual([]);
  });

  it('has no way to decide in the windows that speak', () => {
    const sources = SENDING_FILES.map((path) => ({ path, source: readFileSync(join(UI_ROOT, path), 'utf8') }));

    expect(sources.filter((file) => DECIDING.test(file.source)).map((file) => file.path)).toEqual([]);
  });

  it('is provided only by the windows that send', () => {
    expect(files.filter((file) => PROVIDES.test(file.source)).map((file) => file.path).sort()).toEqual([...PROVIDING_FILES].sort());
  });
});
