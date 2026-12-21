// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the client-shell detection: whether Ratio runs inside the client shell is decided only by KcShellHostService of
 * CogiArt.Common. No production source under src names a shell query parameter, an alias or the marker on the window.
 */
import { readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const KNOWN_FILE = 'src/app/presentation/surface/shell/shell.component.ts';

const FORBIDDEN: readonly { name: string; pattern: RegExp }[] = [
  { name: 'shell= query parameter', pattern: /\bshell=/ },
  { name: 'query parameter pattern for shell', pattern: /\[\?&\]\s*shell/ },
  { name: 'get(shell)', pattern: /\.get\(\s*['"`]shell['"`]\s*\)/ },
  { name: 'shell marker on the window', pattern: /__[A-Za-z]*_?SHELL__/ },
];

const toPosix = (value: string): string => value.split('\\').join('/');
const isProductionTypeScript = (path: string): boolean =>
  path.endsWith('.ts') && !path.endsWith('.spec.ts') && !path.endsWith('.testing.ts') && !path.endsWith('.d.ts') &&
  !toPosix(path).includes('/testing/');

describe('client-shell detection', () => {
  const files = collectFiles(join(UI_ROOT, 'src'), isProductionTypeScript, BUILD_OUTPUT_FOLDERS);

  it('scans the production sources', () => {
    expect(files.map((file) => toPosix(relative(UI_ROOT, file)))).toContain(KNOWN_FILE);
  });

  it('detects the shell only through KcShellHostService: no query parameter, alias or window marker in a source', () => {
    const offenders = files.flatMap((file) => {
      const source = readFileSync(file, 'utf8');
      return FORBIDDEN.filter(({ pattern }) => pattern.test(source)).map(({ name }) => `${toPosix(relative(UI_ROOT, file))}: ${name}`);
    });
    expect(offenders).toEqual([]);
  });
});
