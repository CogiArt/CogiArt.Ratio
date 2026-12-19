// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { memoryErrorKey } from './memory-error.helper';

describe('memoryErrorKey', () => {
  it.each([
    ['TextInvalid', 400, 'regista.memory.error.text-invalid'],
    ['MemoryFull', 409, 'regista.memory.error.full'],
    ['NotAllowed', 409, 'regista.memory.error.not-allowed'],
    ['Duplicate', 409, 'regista.memory.error.duplicate'],
    ['ReplacedItemChanged', 409, 'regista.memory.error.replaced-changed'],
    ['KeywordsInvalid', 400, 'regista.memory.error.keywords-invalid'],
  ])('maps the problem code %s to its text', (code, status, key) => {
    expect(memoryErrorKey(new HttpErrorResponse({ status, error: { code } }))).toBe(key);
  });

  it('maps 404 to not found and anything else to failed', () => {
    expect(memoryErrorKey(new HttpErrorResponse({ status: 404 }))).toBe('regista.memory.error.not-found');
    expect(memoryErrorKey(new HttpErrorResponse({ status: 500, error: { code: 'Other' } }))).toBe('regista.memory.error.failed');
    expect(memoryErrorKey(new Error('x'))).toBe('regista.memory.error.failed');
  });

  it('maps an inherited property name used as a problem code to failed', () => {
    expect(memoryErrorKey(new HttpErrorResponse({ status: 409, error: { code: 'constructor' } }))).toBe('regista.memory.error.failed');
  });
});
