// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for Rule 6 in the UI: a segment of kind Speech comes only from the origins Typed and Dictated of the shared bar. The constant
 * SPEECH and the string 'Speech' live in two files only (run.constants.ts, segment-kind-of-origin.helper.ts); the mapping table has
 * exactly Typed and Dictated as Speech and Foreign as Pasted; no source maps another origin to Speech; the origin names come from
 * KcBarOrigin of @cogiart/common/bar and are never written as strings or declared again outside the mapping helper.
 */
import { readFileSync } from 'fs';
import { basename, dirname, relative } from 'path';
import { fileURLToPath } from 'url';
import { KcBarOrigin } from '@cogiart/common/bar';
import { SEGMENT_KIND_OF_ORIGIN } from './domain/helpers/segment-kind-of-origin.helper';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from './testing/source-files.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const MAPPING_FILE = 'segment-kind-of-origin.helper.ts';
const CONSTANTS_FILE = 'run.constants.ts';
const SPEECH_FILES: readonly string[] = [MAPPING_FILE, CONSTANTS_FILE];
const OWNER_SPEECH_ORIGINS: readonly string[] = ['Typed', 'Dictated'];
const SPEECH_CONSTANT = /(?<![A-Za-z0-9_])SPEECH(?![A-Za-z0-9_])/;
const SPEECH_LITERAL = /['"`]Speech['"`]/;
const SPEECH_ASSIGNMENT = /([A-Za-z0-9_.\]['"]+?)\s*:\s*SPEECH(?![A-Za-z0-9_])/g;
const ORIGIN_LITERAL = /['"`](Typed|Dictated|Foreign)['"`]/;
const ORIGIN_KEY = /(?<![A-Za-z0-9_.])(Typed|Dictated|Heard|Foreign)\s*:/;
const ORIGIN_DECLARATION = /\b(?:const|let|var|enum|class|interface|type)\s+KcBarOrigin\b/;
const ORIGIN_IMPORT = /import\s*\{[^}]*\bKcBarOrigin\b[^}]*\}\s*from\s*'@cogiart\/common\/bar'/;
const OWN_SPEECH_ORIGIN = /\bKcBarOrigin\s*(?:\??\.\s*(?:TYPED|DICTATED)\b|\[)/;
const TYPED_EDIT_KIND_NAME = /\bTYPED_EDIT_KIND\b/;
const TYPED_EDIT_FILE = 'domain/helpers/typed-edit.helper.ts';
const MEMORY_EDITOR_FILES: readonly string[] = [
  'presentation/workplace/memory/memory-item-card/memory-item-card.component.ts',
  'presentation/workplace/memory/memory-candidate-card/memory-candidate-card.component.ts',
  'presentation/workplace/memory/guess-card/guess-card.component.ts',
  'presentation/workplace/memory/habit-card/habit-card.component.ts',
  'presentation/workplace/main/correction-card/correction-card.component.ts',
];
const RULE = 'Rule 6 (AGENTS.md): only Typed and Dictated become Speech; Foreign and everything unknown becomes Pasted.';

const sources = collectFiles(APP_ROOT, (path) => path.endsWith('.ts') && !path.endsWith('.spec.ts'), BUILD_OUTPUT_FOLDERS).map((path) => ({
  name: basename(path),
  path: relative(APP_ROOT, path).replaceAll('\\', '/'),
  text: readFileSync(path, 'utf8')
    .replace(/\/\*[\s\S]*?\*\//g, '')
    .replace(/^\s*\/\/.*$/gm, ''),
}));

const ownOriginOffenders = (files: readonly { path: string; text: string }[]) =>
  files
    .filter(
      (file) =>
        (OWN_SPEECH_ORIGIN.test(file.text) && file.path !== TYPED_EDIT_FILE) ||
        (TYPED_EDIT_KIND_NAME.test(file.text) && file.path !== TYPED_EDIT_FILE && !MEMORY_EDITOR_FILES.includes(file.path)),
    )
    .map((file) => file.path);

describe('Rule 6: Speech segments stay tied to the origins Typed and Dictated', () => {
  it('scans the sources', () => {
    expect(sources.length).toBeGreaterThan(10);
    expect(sources.map((source) => source.name)).toEqual(expect.arrayContaining([MAPPING_FILE, CONSTANTS_FILE, 'composer-segments.helper.ts']));
  });

  it('uses the constant SPEECH only in the constants file and the mapping helper', () => {
    const offenders = sources.filter((source) => SPEECH_CONSTANT.test(source.text) && !SPEECH_FILES.includes(source.name)).map((source) => source.path);
    expect(offenders, RULE).toEqual([]);
  });

  it("writes the string 'Speech' only in the constants file", () => {
    const offenders = sources.filter((source) => SPEECH_LITERAL.test(source.text) && source.name !== CONSTANTS_FILE).map((source) => source.path);
    expect(offenders, RULE).toEqual([]);
  });

  it('has exactly Typed and Dictated as Speech, Heard as its own kind and Foreign as Pasted in the mapping table', () => {
    const speech = Object.entries(SEGMENT_KIND_OF_ORIGIN)
      .filter(([, kind]) => kind === 'Speech')
      .map(([origin]) => origin)
      .sort();
    expect(speech, RULE).toEqual([...OWNER_SPEECH_ORIGINS].sort());
    expect(SEGMENT_KIND_OF_ORIGIN[KcBarOrigin.FOREIGN], RULE).toBe('Pasted');
    expect(SEGMENT_KIND_OF_ORIGIN[KcBarOrigin.HEARD], RULE).toBe('Heard');
    expect(Object.keys(SEGMENT_KIND_OF_ORIGIN).sort(), RULE).toEqual(Object.values(KcBarOrigin).sort());
  });

  it('maps no origin other than Typed and Dictated to SPEECH in any source', () => {
    const offenders: string[] = [];
    for (const source of sources) {
      for (const match of source.text.matchAll(SPEECH_ASSIGNMENT)) {
        const key = match[1].replace(/^.*[.[]/, '').replace(/['"\]]/g, '');
        if (!OWNER_SPEECH_ORIGINS.includes(key)) {
          offenders.push(`${source.path}: ${match[0]}`);
        }
      }
    }
    expect(offenders, RULE).toEqual([]);
  });

  it('reads the origin names from KcBarOrigin of @cogiart/common/bar and declares them nowhere else', () => {
    expect(Object.values(KcBarOrigin).sort()).toEqual(['Dictated', 'Foreign', 'Heard', 'Typed']);
    const offenders: string[] = [];
    for (const source of sources) {
      if (ORIGIN_LITERAL.test(source.text)) {
        offenders.push(`${source.path}: origin name as a string`);
      }

      if (source.name !== MAPPING_FILE && ORIGIN_KEY.test(source.text)) {
        offenders.push(`${source.path}: origin name as a key`);
      }

      if (ORIGIN_DECLARATION.test(source.text)) {
        offenders.push(`${source.path}: local KcBarOrigin declaration`);
      }

      if (/\bKcBarOrigin\b/.test(source.text) && !ORIGIN_IMPORT.test(source.text)) {
        offenders.push(`${source.path}: KcBarOrigin not imported from @cogiart/common/bar`);
      }
    }
    expect(offenders, RULE).toEqual([]);
  });

  it('takes an owner origin by name only in the typed-edit helper, and its kind only in the memory editors', () => {
    expect(sources.map((source) => source.path)).toEqual(expect.arrayContaining([TYPED_EDIT_FILE, ...MEMORY_EDITOR_FILES]));
    expect(ownOriginOffenders(sources), RULE).toEqual([]);
  });

  it('catches a third file that does any of it', () => {
    const third = [
      'const kind = segmentKindOfOrigin(KcBarOrigin.TYPED);',
      'run.origin = KcBarOrigin.DICTATED;',
      'const origin = KcBarOrigin[name];',
      'const kind = TYPED_EDIT_KIND;',
    ].map((text, index) => ({ path: `presentation/third-${index}.component.ts`, text }));

    expect(ownOriginOffenders(third)).toEqual(third.map((file) => file.path));
  });
});
