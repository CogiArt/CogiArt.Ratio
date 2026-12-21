// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { memoryErrorKey } from './memory-error.helper';

describe('memoryErrorKey', () => {
  it.each([
    ['TextInvalid', 400, 'ratio.memory.error.text-invalid'],
    ['MemoryFull', 409, 'ratio.memory.error.full'],
    ['NotAllowed', 409, 'ratio.memory.error.not-allowed'],
    ['Duplicate', 409, 'ratio.memory.error.duplicate'],
    ['ReplacedItemChanged', 409, 'ratio.memory.error.replaced-changed'],
    ['KeywordsInvalid', 400, 'ratio.memory.error.keywords-invalid'],
  ])('maps the problem code %s to its text', (code, status, key) => {
    expect(memoryErrorKey(new HttpErrorResponse({ status, error: { code } }))).toBe(key);
  });

  it('maps 404 to not found and anything else to failed', () => {
    expect(memoryErrorKey(new HttpErrorResponse({ status: 404 }))).toBe('ratio.memory.error.not-found');
    expect(memoryErrorKey(new HttpErrorResponse({ status: 500, error: { code: 'Other' } }))).toBe('ratio.memory.error.failed');
    expect(memoryErrorKey(new Error('x'))).toBe('ratio.memory.error.failed');
  });

  it('maps an inherited property name used as a problem code to failed', () => {
    expect(memoryErrorKey(new HttpErrorResponse({ status: 409, error: { code: 'constructor' } }))).toBe('ratio.memory.error.failed');
  });
});
