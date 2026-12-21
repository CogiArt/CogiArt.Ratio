// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isAuthPageUrl, safeReturnUrl } from './return-url.helper';

describe('return URL', () => {
  it.each(['/memory', '/settings?section=ai', '/ratio'])('keeps the in-app path %s', (url) => {
    expect(safeReturnUrl(url)).toBe(url);
  });

  it.each([null, undefined, '', '//evil.example', '/\\evil', 'https://evil.example', '/%2Fevil', '/%5Cevil', '/%E0%A4%A', '/login', '/setup?x=1', '/a\u0001b'])(
    'leads %s to the main page',
    (url) => {
      expect(safeReturnUrl(url)).toBe('/ratio');
    },
  );

  it('knows the two auth pages with a query or a trailing slash', () => {
    expect(isAuthPageUrl('/login?returnUrl=%2Fmemory')).toBe(true);
    expect(isAuthPageUrl('/SETUP/')).toBe(true);
    expect(isAuthPageUrl('/ratio')).toBe(false);
  });
});
