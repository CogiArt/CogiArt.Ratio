// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the owner reads in place of a placeholder, only on the screen: the name Ratio was given for it, else for the labelled kinds a
 * numbered word such as "person 1". A conversation without the names field is shown exactly as written. Stored and spoken texts keep
 * the placeholders.
 */
import { LABELLED_PLACEHOLDER_KINDS, PLACEHOLDER_LABEL_KEY_PREFIX } from '../constants/readable-names.constants';
import { ReadableNames } from '../models/runs/readable-names.type';

const PLACEHOLDER = /(?<![\p{L}\p{N}])(([A-Z]{2,8})-\d{4})(-\d)?(s)?(?![\p{L}\p{N}])/gu;
const FORMATTING_MARKS = /[*`|[\]<>\\]/g;
const LEADING_MARKS = /^[\s#>+-]+/;

export function conversationNames(runs: readonly { readonly names?: ReadableNames }[]): ReadableNames | undefined {
  const lists = runs.flatMap((run) => (run.names ? [run.names] : []));
  if (lists.length === 0) return undefined;

  const names = new Map<string, string | null>();
  for (const [placeholder, value] of lists.flatMap((list) => Object.entries(list))) {
    names.set(placeholder, !names.has(placeholder) || names.get(placeholder) === value ? value : null);
  }

  return Object.fromEntries([...names].filter((entry): entry is [string, string] => !!entry[1]));
}

export function placeholderNumbers(texts: readonly string[]): ReadonlyMap<string, number> {
  const numbers = new Map<string, number>();
  const counts = new Map<string, number>();
  for (const [, placeholder, kind] of texts.join('\n').matchAll(PLACEHOLDER)) {
    if (!numbers.has(placeholder)) {
      const next = (counts.get(kind) ?? 0) + 1;
      counts.set(kind, next);
      numbers.set(placeholder, next);
    }
  }

  return numbers;
}

const plain = (value: string): string => value.replace(FORMATTING_MARKS, '').replace(LEADING_MARKS, '');

export function shownText(
  text: string,
  names: ReadableNames | undefined,
  numbers: ReadonlyMap<string, number>,
  translate: (key: string, params: Readonly<Record<string, number>>) => string,
  formatted: boolean,
): string {
  if (!names) return text;

  return text.replace(PLACEHOLDER, (whole, placeholder: string, kind: string, part?: string, ending?: string) => {
    const full = placeholder + (part ?? '');
    const name = Object.hasOwn(names, full) ? names[full] : '';
    if (name) return (formatted ? plain(name) : name) + (ending ?? '');
    if (!LABELLED_PLACEHOLDER_KINDS.includes(kind)) return whole;

    return translate(PLACEHOLDER_LABEL_KEY_PREFIX + kind, { number: numbers.get(placeholder) ?? 1 });
  });
}
