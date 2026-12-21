// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard: a command symbol that carries a meaning across the apps (circling or turning arrows, magnifying glass, step back, cloud with an
 * arrow down) comes from the one vocabulary of CogiArt.Common (COMMAND_ICONS in core/icon-command/command-icons.constants.ts). Ratio
 * sources never name those FontAwesome symbols themselves, under any alias; a symbol the vocabulary lacks is a wish for CogiArt.Common in AGENTS.md.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const SCANNED_ROOT = 'src';
const THIS_GUARD = 'src/app/command-icons-vocabulary.guard.spec.ts';
const COMMON_VOCABULARY = '../common/CogiArt.Common/CogiArt.Common.Ui/src/core/icon-command/command-icons.constants.ts';
const TYPESCRIPT_EXTENSION = '.ts';
const TEMPLATE_EXTENSION = '.html';
const MEANING_ICON =
  /\bfa(?:\w*Rotate\w*|Sync\w*|Refresh|Redo\w*|Undo\w*|Repeat|History|ArrowsSpin|MagnifyingGlass|Search|BackwardStep|StepBackward|CloudArrowDown|CloudDownload\w*)\b/;
const RULE =
  'Command symbols with a meaning (start a pass, look up, restart, update a list, undo) come from COMMAND_ICONS of CogiArt.Common ' +
  '(core/icon-command/command-icons.constants.ts); never name the FontAwesome icon in a Ratio file. Circling arrows mean "start a pass" and nothing else.';

const toPosix = (value: string): string => value.split('\\').join('/');

const collect = (extension: string): string[] =>
  collectFiles(join(UI_ROOT, SCANNED_ROOT), (path) => path.endsWith(extension), BUILD_OUTPUT_FOLDERS).map((path) =>
    toPosix(relative(UI_ROOT, path)),
  );

describe('command symbols with a meaning come from the CogiArt.Common vocabulary', () => {
  const source = (file: string): string => readFileSync(join(UI_ROOT, file), 'utf8');

  it('finds the symbols in the vocabulary of CogiArt.Common', () => {
    expect(MEANING_ICON.test(source(COMMON_VOCABULARY))).toBe(true);
  });

  it('names a symbol with a meaning in no Ratio source or template', () => {
    const files = [...collect(TYPESCRIPT_EXTENSION), ...collect(TEMPLATE_EXTENSION)].filter((file) => file !== THIS_GUARD);
    const offenders = files.filter((file) => MEANING_ICON.test(source(file)));

    expect(files.length).toBeGreaterThan(0);
    expect(offenders, RULE).toEqual([]);
  });

  it('recognises the symbols it guards against', () => {
    expect(MEANING_ICON.test("import { faRotateRight } from '@fortawesome/free-solid-svg-icons';")).toBe(true);
    expect(MEANING_ICON.test('faMagnifyingGlass')).toBe(true);
    expect(MEANING_ICON.test('faCheck')).toBe(false);
    expect(MEANING_ICON.test('faSyncAlt')).toBe(true);
  });
});
