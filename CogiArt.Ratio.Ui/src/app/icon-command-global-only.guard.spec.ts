// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard: the look of an icon command (a button with the directive appIconCommand) comes from the global stylesheet only. A component
 * stylesheet that includes or defines a mixin for that look (instead of the global rule) is the way a new icon command once appeared as the bare browser button.
 * The partial and the global stylesheet that loads it (kc-global.scss) belong to CogiArt.Common; no Ratio stylesheet loads it again.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const APP_STYLESHEET = 'src/app/presentation/surface/shell/shell.component.scss';
const COMMON_STYLES = '../common/CogiArt.Common/CogiArt.Common.Ui/src/core/styles';
const COMMON_GLOBAL_STYLESHEET = `${COMMON_STYLES}/kc-global.scss`;
const ICON_COMMAND_PARTIAL = `${COMMON_STYLES}/standard-styles/standard-icon-command.scss`;
const SCANNED_ROOTS: readonly string[] = ['src'];
const STYLESHEET_EXTENSION = '.scss';
const BASE_LOOK_LINE = /^[ \t]*@(?:mixin|include)\s+(?:[\w-]+\.)?icon-command(?![\w-])/m;
const GLOBAL_RULE_LINE = /^\.icon-command\s*\{/m;
const PARTIAL_USE = /@(use|forward|import)\s+["'](?:[^"']*\/)?standard-icon-command(\.scss)?["']/;
const RULE =
  'The base look of .icon-command lives in standard-icon-command.scss of CogiArt.Common and is loaded once by its kc-global.scss ' +
  '(first entry of the styles in angular.json). A Ratio stylesheet must not include or define a mixin for it; it may only override what is special to it ' +
  '(size, margin) in its own .icon-command rule.';

const toPosix = (value: string): string => value.split('\\').join('/');

const collectStylesheets = (directory: string): string[] =>
  collectFiles(directory, (path) => path.endsWith(STYLESHEET_EXTENSION), BUILD_OUTPUT_FOLDERS).map((path) =>
    toPosix(relative(UI_ROOT, path)),
  );

describe('the look of an icon command is emitted by the global stylesheet only', () => {
  const stylesheets = SCANNED_ROOTS.flatMap((root) => collectStylesheets(join(UI_ROOT, root)));
  const source = (file: string): string => readFileSync(join(UI_ROOT, file), 'utf8');

  it('scans the Ratio stylesheets; the CogiArt.Common partial holds the one global rule and kc-global.scss loads it', () => {
    expect(stylesheets).toContain(APP_STYLESHEET);
    expect(GLOBAL_RULE_LINE.test(source(ICON_COMMAND_PARTIAL)), RULE).toBe(true);
    expect(PARTIAL_USE.test(source(COMMON_GLOBAL_STYLESHEET)), RULE).toBe(true);
  });

  it('never loads the partial again from a Ratio stylesheet', () => {
    const users = stylesheets.filter((file) => PARTIAL_USE.test(source(file)));

    expect(users, RULE).toEqual([]);
  });

  it('keeps every mixin or include of an icon command look out of all stylesheets', () => {
    const offenders = stylesheets.filter((file) => BASE_LOOK_LINE.test(source(file)));

    expect(offenders, RULE).toEqual([]);
  });

  it('recognises the includes and loads it guards against', () => {
    expect(BASE_LOOK_LINE.test('.icon-command {\n  @include page.icon-command;\n}')).toBe(true);
    expect(BASE_LOOK_LINE.test('@mixin icon-command {\n}')).toBe(true);
    expect(BASE_LOOK_LINE.test('  @include icon-command;')).toBe(true);
    expect(BASE_LOOK_LINE.test('.icon-command {\n  width: 28px;\n}')).toBe(false);
    expect(BASE_LOOK_LINE.test('@include icon-command-row;')).toBe(false);
    expect(PARTIAL_USE.test('@use "standard-styles/standard-icon-command.scss";')).toBe(true);
    expect(PARTIAL_USE.test('@use "standard-styles/standard-button.scss";')).toBe(false);
  });
});
