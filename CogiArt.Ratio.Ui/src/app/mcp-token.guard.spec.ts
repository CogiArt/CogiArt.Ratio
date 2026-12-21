// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the token of an external AI tool (MCP): Ratio is an MCP client and keeps the MCP server area of CogiArt.Common (the token
 * card, the created-token type, the data service of the tokens, the public address) off. No production file imports '@cogiart/common/mcp'
 * (only '@cogiart/common/mcp-client' is allowed), no file names the token card or its types, no file that uses the client area touches
 * browser storage, the history or the address, or logs, and no text of the four language files carries a token.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { UI_LANGUAGES } from '@cogiart/common/core';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const I18N_FOLDER = join(UI_ROOT, 'src', 'i18n');
const KNOWN_FILE = 'src/app/app.config.ts';
const SERVER_AREA_IMPORT = /from\s*['"]@cogiart\/common\/mcp(?:\/[^'"]*)?['"]/;
const CLIENT_AREA_IMPORT = /from\s*['"]@cogiart\/common\/mcp-client(?:\/[^'"]*)?['"]/;
const SERVER_AREA_NAMES = /\b(?:KcMcpTokenCardComponent|KC_MCP_PUBLIC_BASE_URL|CreatedMcpToken|DataMcpService)\b|<kc-mcp-token-card\b/;
const BROWSER_MEMORY: readonly { name: string; pattern: RegExp }[] = [
  { name: 'localStorage', pattern: /\blocalStorage\b/ },
  { name: 'sessionStorage', pattern: /\bsessionStorage\b/ },
  { name: 'indexedDB', pattern: /\bindexedDB\b/ },
  { name: 'document.cookie', pattern: /\bdocument\s*\.\s*cookie\b/ },
  { name: 'history', pattern: /\bhistory\s*\.\s*(?:state|pushState|replaceState)\b/ },
  { name: 'location', pattern: /\b(?:window\s*\.\s*)?location\s*\.\s*(?:href|hash|search|assign|replace)\b/ },
  { name: 'console', pattern: /\bconsole\s*\./ },
];
const TOKEN_SHAPE = /ratio_mcp_[A-Za-z0-9_-]{4,}/;

const toPosix = (value: string): string => value.split('\\').join('/');
const isProduction = (path: string): boolean =>
  (path.endsWith('.ts') || path.endsWith('.html')) &&
  !path.endsWith('.spec.ts') &&
  !path.endsWith('.testing.ts') &&
  !path.endsWith('.d.ts') &&
  !toPosix(path).includes('/testing/');

export const importsServerArea = (source: string): boolean => SERVER_AREA_IMPORT.test(source);
export const usesClientArea = (source: string): boolean => CLIENT_AREA_IMPORT.test(source);
export const namesServerArea = (source: string): boolean => SERVER_AREA_NAMES.test(source);
export const browserMemoryIn = (source: string): string[] => BROWSER_MEMORY.filter(({ pattern }) => pattern.test(source)).map(({ name }) => name);
export const tokensInTexts = (texts: Readonly<Record<string, unknown>>): string[] =>
  Object.entries(texts)
    .filter(([, text]) => typeof text === 'string' && TOKEN_SHAPE.test(text))
    .map(([key]) => key);

describe('the token of an external AI tool', () => {
  const files = collectFiles(join(UI_ROOT, 'src'), isProduction, BUILD_OUTPUT_FOLDERS).map((file) => ({
    path: toPosix(relative(UI_ROOT, file)),
    source: readFileSync(file, 'utf8'),
  }));
  const catalogues = UI_LANGUAGES.map((language) => ({
    language,
    texts: JSON.parse(readFileSync(join(I18N_FOLDER, `${language}.json`), 'utf8')) as Record<string, unknown>,
  }));

  describe('rule', () => {
    it('tells the server area from the client area', () => {
      expect(importsServerArea("import { KcMcpTokenCardComponent } from '@cogiart/common/mcp';")).toBe(true);
      expect(importsServerArea("import { X } from '@cogiart/common/mcp/shared/y';")).toBe(true);
      expect(importsServerArea("import { X } from '@cogiart/common/mcp-client';")).toBe(false);
      expect(usesClientArea("import { X } from '@cogiart/common/mcp-client';")).toBe(true);
      expect(namesServerArea('<kc-mcp-token-card />')).toBe(true);
      expect(namesServerArea('private readonly created: CreatedMcpToken;')).toBe(true);
      expect(namesServerArea('<kc-mcp-client-audit-card />')).toBe(false);
    });

    it('finds browser memory and a token in a text', () => {
      expect(browserMemoryIn('localStorage.setItem("k", token); history.pushState({ token }, "")')).toEqual(['localStorage', 'history']);
      expect(browserMemoryIn('console.log(token)')).toEqual(['console']);
      expect(browserMemoryIn('const shown = this.tokens();')).toEqual([]);
      expect(tokensInTexts({ 'ratio.x': 'Bearer ratio_mcp_AbCdEfGh' })).toEqual(['ratio.x']);
      expect(tokensInTexts({ 'ratio.y': 'name it RATIO_MCP_KEY' })).toEqual([]);
    });
  });

  it('scans the app and finds the client area in use', () => {
    expect(files.map((file) => file.path)).toContain(KNOWN_FILE);
    expect(files.filter((file) => usesClientArea(file.source)).length).toBeGreaterThan(0);
  });

  it('keeps the MCP server area of the library out of the app', () => {
    const offenders = files.filter((file) => importsServerArea(file.source) || namesServerArea(file.source)).map((file) => file.path);

    expect(offenders).toEqual([]);
  });

  it('keeps every file that uses the client area away from browser storage, the history, the address and the log', () => {
    const offenders = files
      .filter((file) => usesClientArea(file.source))
      .map((file) => ({ path: file.path, found: browserMemoryIn(file.source) }))
      .filter((file) => file.found.length > 0)
      .map((file) => `${file.path}: ${file.found.join(', ')}`);

    expect(offenders).toEqual([]);
  });

  it.each([...UI_LANGUAGES])('has no token in a text of %s', (language) => {
    const texts = catalogues.find((catalogue) => catalogue.language === language)?.texts ?? {};

    expect(tokensInTexts(texts)).toEqual([]);
  });
});
