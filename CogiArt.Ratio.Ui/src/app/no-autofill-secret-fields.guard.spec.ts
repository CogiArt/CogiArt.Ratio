// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard: every secret field in a Ratio template keeps password managers away, so the browser never fills the owner's Ratio password into it and Save
 * never sends that password to a model provider. A raw type="password" input (or one whose [type] is bound) carries the directive ratioNoAutofill
 * (the Dictor rule). The sign-in, setup and key fields that need no mark come from the cards of CogiArt.Common, which handle their own fields and
 * are not Ratio templates; Ratio has no template that is exempt.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const TEMPLATE_EXTENSION = '.html';
const toPosix = (value: string): string => value.split('\\').join('/');
const KNOWN_TEMPLATE = 'presentation/workplace/settings/settings-page.component.html';
const TAGS = /<input\b[^>]*>/gis;
const RAW_PASSWORD_FIELD = /\btype\s*=\s*["']password["']|\[type\]\s*=/i;
const NO_AUTOFILL = /\bratioNoAutofill\b/;
const RULE =
  'Every secret field of a Ratio template must keep password managers away: a raw type="password" input (or one whose [type] is bound) ' +
  'carries ratioNoAutofill. Sign-in, setup and key fields that need no mark come from the cards of CogiArt.Common, not from a Ratio template.';

const templates = (): string[] =>
  collectFiles(APP_ROOT, (path) => path.endsWith(TEMPLATE_EXTENSION), BUILD_OUTPUT_FOLDERS).map((path) =>
    toPosix(relative(APP_ROOT, path)),
  );

function offendersIn(source: string): string[] {
  return Array.from(source.matchAll(TAGS))
    .map(([tag]) => tag)
    .filter((tag) => RAW_PASSWORD_FIELD.test(tag) && !NO_AUTOFILL.test(tag))
    .map((tag) => tag.replace(/\s+/g, ' '));
}

describe('secret fields keep password managers away', () => {
  describe('rule', () => {
    it('flags a raw password input without the directive, also with autocomplete', () => {
      expect(offendersIn('<input type="password" id="a" />')).toHaveLength(1);
      expect(offendersIn('<input [type]="kind()" />')).toHaveLength(1);
      expect(offendersIn('<input\n type="password" autocomplete="new-password" />')).toHaveLength(1);
    });

    it('accepts the marked forms and ignores other inputs', () => {
      expect(offendersIn('<input\n type="password" ratioNoAutofill />')).toEqual([]);
      expect(offendersIn('<input [type]="kind()" ratioNoAutofill />')).toEqual([]);
      expect(offendersIn('<input type="text" id="a" />')).toEqual([]);
    });
  });

  it('scans the templates of the app', () => {
    expect(templates()).toContain(KNOWN_TEMPLATE);
  });

  it('marks every secret field of a Ratio template', () => {
    const offenders = templates().flatMap((path) => offendersIn(readFileSync(join(APP_ROOT, path), 'utf8')).map((tag) => `${path}: ${tag}`));

    expect({ offenders, rule: RULE }).toEqual({ offenders: [], rule: RULE });
  });
});
