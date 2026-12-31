// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard: the text colours Ratio sets on its pages keep the WCAG AA contrast (4.5:1) against the workplace and card backgrounds in every
 * theme, and the small text on a tinted box also against that box, computed from the resolved values of CogiArt.Common's colour themes; the pale caption token colorSubHeadline (1.7:1 in the
 * light theme) is not used in Ratio's stylesheets; the shell pages take the shell padding and set no left inset of their own.
 */
import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { collectFiles } from './testing/source-files.testing';
import { COMMON_STYLES_FOLDER } from './testing/style-tokens.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const STYLES = resolve(UI_ROOT, COMMON_STYLES_FOLDER, 'standard-styles');
const ROOT_THEME = 'light';
const AA_TEXT_RATIO = 4.5;
const MAX_REFERENCE_DEPTH = 10;
const HEX_COLOUR = /^#([0-9a-f]{3}|[0-9a-f]{6})$/i;
const PALE_TOKEN = '--colorSubHeadline';
const TEXT_TOKENS: readonly string[] = ['--colorLabel', '--colorHeadline', '--colorWorkplaceHeadline', '--standartTextColor'];
const BACKGROUND_TOKENS: readonly string[] = ['--backgroundColorWorkplace', '--backgroundColorCard'];
const TINTED_GROUND = '--backgroundColorSubCards';
/** Small text that stands on a tinted box, where the pale text colours are not readable in the dark theme. */
const TEXT_ON_TINTED_GROUND: readonly (readonly [string, string])[] = [
  ['main/correction-card/correction-card', 'ratio-correction-label'],
  ['main/help-preview/help-preview', 'help-heading'],
  ['main/help-preview/help-preview', 'help-line'],
  ['memory/memory-candidate-card/memory-candidate-card', 'ratio-memory-original-label'],
  ['memory/memory-candidate-card/memory-candidate-card', 'ratio-memory-hint'],
  ['memory/memory-item-card/memory-item-card', 'ratio-memory-dates'],
  ['memory/memory-item-card/memory-item-card', 'ratio-memory-hint'],
  ['overview/open-items/open-items', 'open-items-detail'],
  ['overview/open-items/open-items', 'open-items-meta'],
  ['overview/open-items/promised-items/promised-items', 'promised-quote'],
  ['overview/open-items/promised-items/promised-items', 'promised-meta'],
];
const NAMED_COLOURS: ReadonlyMap<string, string> = new Map([
  ['white', '#ffffff'],
  ['black', '#000000'],
]);
const SHELL_PAGE_STYLES: readonly string[] = [
  'presentation/workplace/main/main-page.component.scss',
  'presentation/workplace/memory/memory-page.component.scss',
  'presentation/workplace/settings/settings-page.component.scss',
];
const OWN_INSET = /pageInsetWide|cardInset|padding-inline-start|margin-inline-start:\s*var|margin:\s*0 auto|max-width:\s*\d+rem/;

type Declarations = ReadonlyMap<string, string>;

const declarationsOf = (body: string): Map<string, string> =>
  new Map(Array.from(body.matchAll(/(--[\w-]+)\s*:\s*([^;]+);/g), (match) => [match[1], match[2].trim()]));

const themeBlocks = (scss: string): Map<string, Declarations> => {
  const blocks = new Map<string, Declarations>();
  for (const match of scss.matchAll(/^:root(?:\[data-theme="([\w-]+)"\])?\s*\{([\s\S]*?)^\}/gm)) {
    blocks.set(match[1] ?? ROOT_THEME, declarationsOf(match[2]));
  }
  return blocks;
};

const palette = new Map(
  Array.from(readFileSync(join(STYLES, 'colors.scss'), 'utf8').matchAll(/^\$([\w-]+)\s*:\s*([^;]+);/gm), (match) => [match[1], match[2].trim()]),
);

const hexOfRgb = (value: string): string => {
  const channels = /^rgb\((\d+),\s*(\d+),\s*(\d+)\)$/.exec(value);
  return channels ? `#${channels.slice(1).map((part) => Number(part).toString(16).padStart(2, '0')).join('')}` : value;
};

const resolveColour = (name: string, theme: Declarations, root: Declarations): string => {
  const lookup = (key: string): string | undefined => {
    const value = theme.get(key) ?? root.get(key);
    return value === undefined ? value : (NAMED_COLOURS.get(value) ?? value);
  };
  let value = lookup(name);
  for (let depth = 0; value !== undefined && depth < MAX_REFERENCE_DEPTH; depth++) {
    const reference = /^var\((--[\w-]+)\)$/.exec(value);
    const interpolation = /^#\{colors\.\$([\w-]+)\}$/.exec(value);
    if (reference) value = lookup(reference[1]);
    else if (interpolation) value = palette.get(interpolation[1]);
    else break;
  }
  value = value === undefined ? value : hexOfRgb(value);
  if (value === undefined || !HEX_COLOUR.test(value)) throw new Error(`${name} does not resolve to a hex colour (${value ?? 'undefined'})`);
  return value;
};

const channel = (value: number): number => {
  const scaled = value / 255;
  return scaled <= 0.03928 ? scaled / 12.92 : ((scaled + 0.055) / 1.055) ** 2.4;
};

const luminance = (hex: string): number => {
  const digits = hex.length === 4 ? Array.from(hex.slice(1), (digit) => digit + digit).join('') : hex.slice(1);
  const [red, green, blue] = [0, 2, 4].map((start) => channel(parseInt(digits.slice(start, start + 2), 16)));
  return 0.2126 * red + 0.7152 * green + 0.0722 * blue;
};

const contrast = (first: string, second: string): number => {
  const [lighter, darker] = [luminance(first), luminance(second)].sort((a, b) => b - a);
  return (lighter + 0.05) / (darker + 0.05);
};

describe('text contrast of the colour themes', () => {
  const blocks = themeBlocks(readFileSync(join(STYLES, 'color-themes.scss'), 'utf8'));
  const root = blocks.get(ROOT_THEME) ?? new Map<string, string>();

  it('computes the WCAG ratio', () => {
    expect(contrast('#ffffff', '#000000')).toBeCloseTo(21, 5);
    expect(contrast(resolveColour(PALE_TOKEN, root, root), resolveColour('--backgroundColorWorkplace', root, root))).toBeLessThan(AA_TEXT_RATIO);
  });

  for (const [theme, declarations] of blocks) {
    it(`keeps the text colours of the pages at 4.5:1 on the workplace and the card in the ${theme} theme`, () => {
      const failures = TEXT_TOKENS.flatMap((text) =>
        BACKGROUND_TOKENS.map((background) => ({
          text,
          background,
          ratio: contrast(resolveColour(text, declarations, root), resolveColour(background, declarations, root)),
        }))
          .filter(({ ratio }) => ratio < AA_TEXT_RATIO)
          .map(({ text: name, background, ratio }) => `${theme}: ${name} on ${background} is ${ratio.toFixed(2)}:1, needs ${AA_TEXT_RATIO}:1`),
      );
      expect(failures).toEqual([]);
    });
  }

  it.each(TEXT_ON_TINTED_GROUND)('keeps small text on a tinted box at 4.5:1 in every theme (%s, .%s)', (file, name) => {
    const styles = readFileSync(join(APP_ROOT, 'presentation', 'workplace', `${file}.component.scss`), 'utf8');
    const token = new RegExp(`\\.${name}[,\\s][^{}]*\\{[^{}]*\\scolor: var\\((--[\\w-]+)\\)`).exec(styles)?.[1] ?? '';
    const failures = [...blocks]
      .map(([theme, declarations]) => ({
        theme,
        ratio: contrast(resolveColour(token, declarations, root), resolveColour(TINTED_GROUND, declarations, root)),
      }))
      .filter(({ ratio }) => ratio < AA_TEXT_RATIO)
      .map(({ theme, ratio }) => `${theme}: ${token} on ${TINTED_GROUND} is ${ratio.toFixed(2)}:1, needs ${AA_TEXT_RATIO}:1`);
    expect(failures).toEqual([]);
  });
});

describe('the stylesheets of Ratio', () => {
  const stylesheets = collectFiles(APP_ROOT, (path) => path.endsWith('.scss'));

  it('do not use the pale caption token for text', () => {
    expect(stylesheets.filter((file) => readFileSync(file, 'utf8').includes(PALE_TOKEN))).toEqual([]);
  });

  it('give the pages of the shell no left inset, centring or width cap of their own (the shell padding sets the left edge)', () => {
    const offenders = SHELL_PAGE_STYLES.filter((file) => OWN_INSET.test(readFileSync(join(APP_ROOT, file), 'utf8')));
    expect(offenders).toEqual([]);
  });
});
