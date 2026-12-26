// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isAuthPageUrl, safeReturnUrl } from './return-url.helper';

describe('return URL', () => {
  it.each(['/memory', '/settings?section=ai', '/ratio', '/ratio?conversation=current', '/overview'])('keeps the in-app path %s', (url) => {
    expect(safeReturnUrl(url)).toBe(url);
  });

  it.each([null, undefined, '', '//evil.example', '/\\evil', 'https://evil.example', '/%2Fevil', '/%5Cevil', '/%E0%A4%A', '/login', '/setup?x=1', '/a\u0001b'])(
    'leads %s to the overview',
    (url) => {
      expect(safeReturnUrl(url)).toBe('/overview');
    },
  );

  it.each(['/from-house', '/from-house/', '/FROM-HOUSE?x=1', '/from%2Dhouse', '/from-house#kc1=value', '/modal/confirm?ref=run-1'])('never leads to the return page %s', (url) => {
    expect(safeReturnUrl(url)).toBe('/overview');
  });

  it('counts the page the house comes back to as an auth page', () => {
    expect(isAuthPageUrl('/from-house#kc1=value')).toBe(true);
  });

  it('knows the two auth pages with a query or a trailing slash', () => {
    expect(isAuthPageUrl('/login?returnUrl=%2Fmemory')).toBe(true);
    expect(isAuthPageUrl('/SETUP/')).toBe(true);
    expect(isAuthPageUrl('/ratio')).toBe(false);
  });
});
