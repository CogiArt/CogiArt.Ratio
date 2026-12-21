// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard: Ratio's own templates have no secret field. Sign-in, setup and the API keys come from the cards of CogiArt.Common, which keep
 * password managers away themselves; the app has no autofill directive. Every raw type="password" input (or one whose [type] is bound)
 * in a Ratio template is therefore an offence: whoever adds the first secret field ports the no-autofill directive of the Dictor app
 * together with the field and relaxes this guard to require it.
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
const RULE =
  'A raw type="password" input (or one whose [type] is bound) in a Ratio template is not allowed: secret fields come from the ' +
  'cards of CogiArt.Common. Port the no-autofill directive of the Dictor app first, then relax this guard to require it.';

const templates = (): string[] =>
  collectFiles(APP_ROOT, (path) => path.endsWith(TEMPLATE_EXTENSION), BUILD_OUTPUT_FOLDERS).map((path) =>
    toPosix(relative(APP_ROOT, path)),
  );

function offendersIn(source: string): string[] {
  return Array.from(source.matchAll(TAGS))
    .map(([tag]) => tag)
    .filter((tag) => RAW_PASSWORD_FIELD.test(tag))
    .map((tag) => tag.replace(/\s+/g, ' '));
}

describe('secret fields keep password managers away', () => {
  describe('rule', () => {
    it('flags every raw password input, also with autocomplete', () => {
      expect(offendersIn('<input type="password" id="a" />')).toHaveLength(1);
      expect(offendersIn('<input [type]="kind()" />')).toHaveLength(1);
      expect(offendersIn('<input\n type="password" autocomplete="new-password" />')).toHaveLength(1);
    });

    it('ignores other inputs', () => {
      expect(offendersIn('<input type="text" id="a" />')).toEqual([]);
    });
  });

  it('scans the templates of the app', () => {
    expect(templates()).toContain(KNOWN_TEMPLATE);
  });

  it('has no secret field of its own', () => {
    const offenders = templates().flatMap((path) => offendersIn(readFileSync(join(APP_ROOT, path), 'utf8')).map((tag) => `${path}: ${tag}`));

    expect({ offenders, rule: RULE }).toEqual({ offenders: [], rule: RULE });
  });
});
