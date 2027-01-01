// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { conversationNames, placeholderNumbers, shownText } from './readable-names.helper';

const translate = (key: string, params: Readonly<Record<string, number>>) => `${key.split('.').at(-1)} ${params['number']}`;

const show = (text: string, names: Readonly<Record<string, string>> | undefined, markdown = false) =>
  shownText(text, names, placeholderNumbers([text]), translate, markdown);

describe('readable names', () => {
  it('leaves a text as it is in a conversation without the field', () => {
    expect(show('NAME-0412 wrote to MAIL-0001.', undefined)).toBe('NAME-0412 wrote to MAIL-0001.');
  });

  it('puts the name in place of its placeholder, also with a possessive s and a part', () => {
    const names = { 'NAME-0412': 'Vera Testname', 'NAME-0412-1': 'Vera' };

    expect(show('NAME-0412s note: NAME-0412-1 asks NAME-0412.', names)).toBe("Vera Testnames note: Vera asks Vera Testname.");
  });

  it('labels what it cannot resolve, numbered by first appearance within its kind', () => {
    const text = 'NAME-9001 and MAIL-0700, then NAME-0003, NAME-9001-1 and MAIL-0700 again; TEL-0001, IBAN-0002, AHV-0003, ADDR-0004.';

    expect(show(text, {})).toBe('NAME 1 and MAIL 1, then NAME 2, NAME 1 and MAIL 1 again; TEL 1, IBAN 1, AHV 1, ADDR 1.');
  });

  it('keeps other look-alikes and a placeholder inside a word', () => {
    expect(show('ISO-9001, URL-0001, xNAME-0001 and NAME-00012.', {})).toBe('ISO-9001, URL-0001, xNAME-0001 and NAME-00012.');
  });

  it('takes the marks of the formatting out of a name in a formatted text only', () => {
    const names = { 'NAME-0001': '# **Vera** [x](y) `z` |' };

    expect(show('NAME-0001 wrote', names, true)).toBe('Vera x(y) z  wrote');
    expect(show('NAME-0001 wrote', names)).toBe('# **Vera** [x](y) `z` | wrote');
  });

  it('labels a placeholder that came without a value, also when an earlier run had a name for it', () => {
    expect(show('NAME-0412 wrote.', { 'NAME-0412': '' })).toBe('NAME 1 wrote.');
    expect(conversationNames([{ names: { 'NAME-0001': 'Vera' } }, { names: { 'NAME-0001': '' } }])).toEqual({});
    expect(conversationNames([{ names: { 'NAME-0001': '' } }])).toEqual({});
  });

  it('merges the names of the runs and drops a placeholder with two values', () => {
    expect(conversationNames([{}, {}])).toBeUndefined();
    expect(conversationNames([{}, { names: { 'NAME-0001': 'Vera' } }])).toEqual({ 'NAME-0001': 'Vera' });
    expect(
      conversationNames([{ names: { 'NAME-0001': 'Vera', 'NAME-0002': 'Otto' } }, { names: { 'NAME-0001': 'Ada' } }, { names: { 'NAME-0001': 'Vera' } }]),
    ).toEqual({ 'NAME-0002': 'Otto' });
  });
});
