// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the language files of the four UI languages (German, English, French, Italian) in src/i18n: one file per language and no other,
 * the keys of German in every file, no empty text, the placeholders of English in every language, German in Swiss spelling (no "ß")
 * and with du, and every key written in the code exists. Keys are always written out in full in code (never built from pieces), so the
 * scan sees all of them. The sorted keys are pinned by ratio-translations.spec.ts.
 */
import { readdirSync, readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { UI_LANGUAGES } from '@cogiart/common/core';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const I18N_FOLDER = join(UI_ROOT, 'src', 'i18n');
const JSON_EXTENSION = '.json';
const KNOWN_FILE = 'src/app/app.config.ts';
const LIBRARY_CONNECTIONS = '../common/CogiArt.Common/CogiArt.Common.Ui/src/mcp-client/i18n/en.json';
const KEY_PREFIXES: readonly string[] = ['ai-settings', 'mcp-client', 'profile', 'ratio', 'settings', 'speech'];
const PLACEHOLDER = /\{\{\s*([A-Za-z0-9_]+)\s*\}\}/g;
const QUOTED = /(['"`])([a-z][a-z0-9-]*(?:\.[a-z0-9-]+)+)\1/g;
const FORMAL_ADDRESS = /\b(?:Sie|Ihnen|Ihr|Ihre|Ihren|Ihrem|Ihrer|Ihres)\b/;
const LANGUAGES: string[] = [...UI_LANGUAGES];

type Catalogue = Record<string, unknown>;

const toPosix = (value: string): string => value.split('\\').join('/');
const load = (language: string): Catalogue =>
  JSON.parse(readFileSync(join(I18N_FOLDER, `${language}${JSON_EXTENSION}`), 'utf8')) as Catalogue;
const placeholders = (text: string): string[] => [...text.matchAll(PLACEHOLDER)].map((match) => match[1]).sort();

// A fold key names a section of a page and is no text, although it looks like a key.
const FOLD_KEY = /foldKey="[^"]*"/g;

export function keysInSource(source: string): string[] {
  return [...source.replace(FOLD_KEY, '').matchAll(QUOTED)]
    .map((match) => match[2])
    .filter((key) => KEY_PREFIXES.includes(key.split('.')[0]));
}

describe('i18n catalogue', () => {
  const catalogues = new Map<string, Catalogue>(LANGUAGES.map((language) => [language, load(language)]));
  const catalogue = (language: string): Catalogue => catalogues.get(language) ?? {};
  const de = catalogue('de');
  const en = catalogue('en');

  describe('rule', () => {
    it('finds full keys with a known prefix in templates and code, not file names or other dotted strings', () => {
      expect(keysInSource(`{{ 'ratio.chat.title' | translate }} this.translate.instant("ratio.error.busy")`)).toEqual([
        'ratio.chat.title',
        'ratio.error.busy',
      ]);
      expect(keysInSource(`import x from './a.service'; const url = 'api.example.com';`)).toEqual([]);
    });

    it('extracts placeholders and recognises the formal address', () => {
      expect(placeholders('Noch {{seconds}} s, Code {{ code }}')).toEqual(['code', 'seconds']);
      expect(FORMAL_ADDRESS.test('Bitte geben Sie das Passwort ein')).toBe(true);
      expect(FORMAL_ADDRESS.test('Gib dein Passwort ein')).toBe(false);
    });
  });

  it('has one file per UI language and no other file', () => {
    expect(readdirSync(I18N_FOLDER).filter((name) => name.endsWith(JSON_EXTENSION)).sort()).toEqual(LANGUAGES.map((language) => `${language}${JSON_EXTENSION}`).sort());
  });

  it.each(LANGUAGES)('has the keys of German in %s', (language) => {
    expect(Object.keys(catalogue(language)).sort()).toEqual(Object.keys(de).sort());
  });

  it.each(LANGUAGES)('has a non-empty text for every key in %s and the placeholders of English', (language) => {
    const texts = catalogue(language);
    const problems = Object.keys(en).flatMap((key) => {
      const english = en[key];
      const text = texts[key];
      if (typeof english !== 'string' || typeof text !== 'string' || english.trim() === '' || text.trim() === '') {
        return [`${key}: empty or not a text`];
      }
      return placeholders(english).join() === placeholders(text).join() ? [] : [`${key}: placeholders differ`];
    });
    expect(problems).toEqual([]);
  });

  it('writes German in Swiss spelling and with du', () => {
    const problems = Object.entries(de)
      .filter(([, text]) => typeof text === 'string' && (text.includes('ß') || FORMAL_ADDRESS.test(text)))
      .map(([key]) => key);
    expect(problems).toEqual([]);
  });

  it.each(LANGUAGES)('says in %s that an earlier, a replacing or a chosen entry is the version for the model', (language) => {
    const texts = catalogue(language) as Record<string, string>;
    const version = texts['ratio.memory.version'].replace(/\s*:$/, '').toLowerCase();
    for (const key of ['ratio.memory.replace.entry', 'ratio.memory.superseded-by', 'ratio.correction.which']) {
      expect(texts[key].toLowerCase()).toContain(version);
    }
  });

  it('knows every key the code uses', () => {
    // The words of the library's connection card, used again by the list that shows the connections inside a frame.
    const library = JSON.parse(readFileSync(join(UI_ROOT, LIBRARY_CONNECTIONS), 'utf8')) as Catalogue;
    const files = collectFiles(
      join(UI_ROOT, 'src', 'app'),
      (path) => (path.endsWith('.ts') || path.endsWith('.html')) && !path.endsWith('.spec.ts'),
      BUILD_OUTPUT_FOLDERS,
    );
    expect(files.map((file) => toPosix(relative(UI_ROOT, file)))).toContain(KNOWN_FILE);
    const missing = files.flatMap((file) =>
      keysInSource(readFileSync(file, 'utf8'))
        .filter((key) => !(key in en) && !(key in library))
        .map((key) => `${toPosix(relative(UI_ROOT, file))}: ${key}`),
    );
    expect(missing).toEqual([]);
  });
});
