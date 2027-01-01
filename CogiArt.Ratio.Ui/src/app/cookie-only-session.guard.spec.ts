// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the cookie-only session: the session lives in the HttpOnly cookie of the API. Production code never sets an
 * Authorization header, never names a token, never touches sessionStorage, IndexedDB or document.cookie, and never uses localStorage.
 * The one browser store is the preference store of CogiArt.Common (compiled into Ratio from the submodule, scanned here too), under
 * Ratio's prefix: the theme, the language and the speech input preferences of this device (microphone id and name, speech pause, talk
 * mode, the speech interruption switch) and which explanations are open, and that the notice before the
 * first spoken conversation was read (the version of its text and the date), and whether the person signed out on a page (one fixed word). None of them is a secret or a session. The one file that
 * names the bearer header is the connection example of the MCP token card of CogiArt.Common: it builds the text the owner copies into
 * an AI tool, with the placeholder <TOKEN> in place of a token, and sends nothing. Three files of CogiArt.Common touch sessionStorage, for
 * this window and without a secret or a session: the reload after an update remembers which address was loaded again and when, so that it
 * never loops, and the sign-in at the house keeps the path of the page the owner wanted until the way back, and nothing of the answer; the
 * page that loads a new version by itself keeps the paths of the main scripts it tried, so it never loops.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { RATIO_STORAGE_PREFIX } from './domain/constants/common.constants';
import { CONVERSATION_NOTICE_STORAGE_NAME } from './domain/constants/spoken-conversation.constants';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const KNOWN_FILE = 'src/app/app.config.ts';
const COMMON_UI_SOURCES = '../common/CogiArt.Common/CogiArt.Common.Ui/src';
const PREFERENCE_STORE = `${COMMON_UI_SOURCES}/core/preference-storage.service.ts`;
const STORAGE_KEY_TYPE = `${COMMON_UI_SOURCES}/core/kc-storage-key.type.ts`;
const MCP_SNIPPET_HELPER = `${COMMON_UI_SOURCES}/mcp/shared/mcp-connection-snippets.helper.ts`;
const RELOAD_MARKS = `${COMMON_UI_SOURCES}/reload/kc-reload-after-update.service.ts`;
const RELOAD_CONSTANTS = `${COMMON_UI_SOURCES}/reload/kc-reload.constants.ts`;
// Without this mark a server that keeps answering with a new script name would load the page again and again.
const PAGE_UPDATE = `${COMMON_UI_SOURCES}/core/page-update/kc-page-update.service.ts`;
const PAGE_UPDATE_CONSTANTS = `${COMMON_UI_SOURCES}/core/page-update/kc-page-update.constants.ts`;
const HOUSE_WANTED_PAGE = `${COMMON_UI_SOURCES}/house-return/kc-house-wanted-page.helper.ts`;
const SESSION_STORAGE_FILES: readonly string[] = [RELOAD_MARKS, HOUSE_WANTED_PAGE, PAGE_UPDATE];
const RELOAD_MARKS_DECLARATION = "export const KC_RELOAD_MARKS_KEY = 'kc.reload-after-update';";
const STORAGE_KEY_UNION = /=\s*([^;]+);/;
const ALLOWED_STORAGE_KEYS: readonly string[] = [
  'ratio.language',
  'ratio.theme',
  'ratio.audio-input-device',
  'ratio.audio-input-label',
  'ratio.speech-pause-ms',
  'ratio.talk-mode',
  'ratio.barge-in',
  'ratio.expandedExplanations',
  'ratio.assistant-bar-offset',
  'ratio.assistant-bar-collapsed',
  'ratio.conversation-notice',
  'ratio.signed-out-by-person',
];
const COMMON_FOLDERS_SKIPPED: readonly string[] = [...BUILD_OUTPUT_FOLDERS, 'test-host', 'testing', 'guards'];

const FORBIDDEN: readonly { name: string; pattern: RegExp }[] = [
  { name: 'Authorization header', pattern: /['"`]Authorization['"`]\s*[:,)]|\bAuthorization\s*:/ },
  { name: 'Bearer scheme', pattern: /['"`]Bearer\s/ },
  { name: 'token name', pattern: /\b(?:access|refresh|id|auth|session|bearer)[_-]?token\b/i },
  { name: 'sessionStorage', pattern: /\bsessionStorage\b/ },
  { name: 'IndexedDB', pattern: /\bindexedDB\b/ },
  { name: 'document.cookie', pattern: /\bdocument\s*\.\s*cookie\b/ },
];
const LOCAL_STORAGE = /\blocalStorage\b/;

const toPosix = (value: string): string => value.split('\\').join('/');
const isProductionTypeScript = (path: string): boolean =>
  path.endsWith('.ts') && !path.endsWith('.spec.ts') && !path.endsWith('.testing.ts') && !path.endsWith('.d.ts') &&
  !toPosix(path).includes('/testing/');

function findForbidden(source: string): string[] {
  return FORBIDDEN.filter(({ pattern }) => pattern.test(source)).map(({ name }) => name);
}

describe('cookie-only session', () => {
  const files = [
    ...collectFiles(join(UI_ROOT, 'src'), isProductionTypeScript, BUILD_OUTPUT_FOLDERS),
    ...collectFiles(join(UI_ROOT, COMMON_UI_SOURCES), isProductionTypeScript, COMMON_FOLDERS_SKIPPED),
  ].map((file) => ({
    path: toPosix(relative(UI_ROOT, file)),
    source: readFileSync(file, 'utf8'),
  }));

  describe('rule', () => {
    it('flags a bearer header, token names, session storage, IndexedDB and document.cookie', () => {
      expect(findForbidden('headers: { Authorization: `Bearer ${t}` }')).toEqual(['Authorization header', 'Bearer scheme']);
      expect(findForbidden("headers.set('Authorization', v)")).toEqual(['Authorization header']);
      expect(findForbidden('const accessToken = x;')).toEqual(['token name']);
      expect(findForbidden("store('refresh_token', v)")).toEqual(['token name']);
      expect(findForbidden('sessionStorage.setItem(k, v)')).toEqual(['sessionStorage']);
      expect(findForbidden('window.indexedDB.open(n)')).toEqual(['IndexedDB']);
      expect(findForbidden('const c = document.cookie;')).toEqual(['document.cookie']);
    });

    it('does not flag the session service or the request header', () => {
      expect(findForbidden('this.session.markSignedOut();')).toEqual([]);
      expect(findForbidden("headers: { 'X-Ratio-Request': '1' }")).toEqual([]);
    });
  });

  it('scans the app and the CogiArt.Common sources', () => {
    expect(files.map((file) => file.path)).toContain(KNOWN_FILE);
    expect(files.map((file) => file.path)).toContain(PREFERENCE_STORE);
  });

  it('never sets an Authorization header, names a token or touches other browser storage', () => {
    const offenders = files
      .map((file) => ({ path: file.path, found: findForbidden(file.source) }))
      .filter((file) => file.found.length > 0 && file.path !== MCP_SNIPPET_HELPER)
      .filter((file) => !(SESSION_STORAGE_FILES.includes(file.path) && file.found.join() === 'sessionStorage'))
      .map((file) => `${file.path}: ${file.found.join(', ')}`);
    expect(offenders).toEqual([]);
  });

  it('lets only the MCP connection example name the bearer header, as text with the token placeholder', () => {
    const helper = files.find((file) => file.path === MCP_SNIPPET_HELPER);
    expect(helper?.source).toContain('<TOKEN>');
    expect(helper?.source).not.toMatch(/\bHttpClient\b|\bfetch\(|setHeader|headers\.set/);
  });

  it('lets the reload after an update keep only its marks in sessionStorage', () => {
    const service = files.find((file) => file.path === RELOAD_MARKS)?.source ?? '';
    const calls = service.match(/sessionStorage\.\w+\([^,)]*/g) ?? [];
    expect(calls.length).toBeGreaterThan(0);
    expect(calls.every((call) => call.endsWith('(KC_RELOAD_MARKS_KEY'))).toBe(true);
    expect(service.match(/sessionStorage/g)?.length).toBe(calls.length);
    expect(files.find((file) => file.path === RELOAD_CONSTANTS)?.source).toContain(RELOAD_MARKS_DECLARATION);
  });

  it('lets the sign-in at the house keep the wanted page alone in sessionStorage', () => {
    const source = files.find((file) => file.path === HOUSE_WANTED_PAGE)?.source ?? '';
    const calls = [...source.matchAll(/sessionStorage\.(\w+)\(([^)]+)\)/g)].map((match) => `${match[1]} ${match[2]}`);

    expect(source.match(/\bsessionStorage\b/g)).toHaveLength(calls.length);
    expect(calls.sort()).toEqual(['getItem WANTED_KEY', 'removeItem WANTED_KEY', 'setItem WANTED_KEY, path']);
    expect(source).toContain('path.startsWith(KC_HOUSE_RETURN_PATH)');
  });

  it('lets the page that loads a new version keep only the paths of main scripts in sessionStorage', () => {
    const source = files.find((file) => file.path === PAGE_UPDATE)?.source ?? '';
    const calls = [...source.matchAll(/sessionStorage\.(\w+\([^;]*);/g)].map((match) => match[1]);

    expect(source.match(/\bsessionStorage\b/g)).toHaveLength(calls.length);
    expect(calls).toEqual([
      "getItem(KC_PAGE_UPDATE_TRIED_KEY) ?? '').split('\\n')",
      "setItem(KC_PAGE_UPDATE_TRIED_KEY, [...tried, found].join('\\n'))",
    ]);
    expect(source).toContain('this.reload(view, found.pathname)');
    expect(source.match(/this\.reload\(/g)).toHaveLength(1);
    expect(files.find((file) => file.path === PAGE_UPDATE_CONSTANTS)?.source).toContain("KC_PAGE_UPDATE_TRIED_KEY = 'kc-page-update-tried'");
  });

  it('uses localStorage only in the preference store of CogiArt.Common', () => {
    const offenders = files
      .filter((file) => file.path !== PREFERENCE_STORE && LOCAL_STORAGE.test(file.source))
      .map((file) => file.path);
    expect(offenders).toEqual([]);
  });

  it('lets Ratio name no key of its own for that store', () => {
    const own = files.filter((file) => file.path.startsWith('src/') && /\bas KcStorageKey\b/.test(file.source)).map((file) => file.path);

    expect(own).toEqual([]);
    expect(ALLOWED_STORAGE_KEYS).toContain(`${RATIO_STORAGE_PREFIX}${CONVERSATION_NOTICE_STORAGE_NAME}`);
  });

  it('stores only the language, the theme, the speech input preferences, the read notice, the place of the input bar and that the person signed out, under the ratio. prefix', () => {
    const union = readFileSync(join(UI_ROOT, STORAGE_KEY_TYPE), 'utf8').match(STORAGE_KEY_UNION)?.[1] ?? '';
    const keys = union
      .split('|')
      .map((part) => part.trim().replace(/['"]/g, ''))
      .filter((part) => part !== '')
      .map((part) => `${RATIO_STORAGE_PREFIX}${part}`);

    expect(keys.sort()).toEqual([...ALLOWED_STORAGE_KEYS].sort());
  });
});
