// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { existsSync, readFileSync } from 'fs';
import { dirname, join } from 'path';
import { fileURLToPath } from 'url';

const UI_ROOT = join(dirname(fileURLToPath(import.meta.url)), '../..');
const ICON_PATH = 'assets/favicon.svg';

describe('the favicon', () => {
  const read = (path: string): string => readFileSync(join(UI_ROOT, path), 'utf8');

  it('is referenced by the index page, so the browser does not ask for /favicon.ico', () => {
    expect(read('src/index.html')).toContain('<link rel="icon" type="image/svg+xml" href="' + ICON_PATH + '" />');
  });

  it('is copied into the build', () => {
    const assets = JSON.parse(read('angular.json')).projects['ratio-ui'].architect.build.options.assets;

    expect(assets).toEqual([{ glob: 'favicon.svg', input: 'src/assets', output: 'assets' }]);
  });

  it('is a plain drawing the content security policy lets through: no script, style or outside reference', () => {
    expect(existsSync(join(UI_ROOT, 'src', ICON_PATH))).toBe(true);
    expect(read('src/' + ICON_PATH)).not.toMatch(/<script|<style|style=|href=|url\(/);
  });
});
