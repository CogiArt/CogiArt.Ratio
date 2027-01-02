// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DEV_BUILD_KEY, SOURCE_CODE_URL } from '../constants/source-code.constants';
import { toSourceCodeUrl } from './source-code-url.helper';

describe('toSourceCodeUrl', () => {
  it('links a development build to the repository', () => {
    expect(toSourceCodeUrl(DEV_BUILD_KEY)).toBe(SOURCE_CODE_URL);
  });

  it('links a release build to exactly the commit it was built from', () => {
    expect(toSourceCodeUrl('abc123')).toBe(`${SOURCE_CODE_URL}/tree/abc123`);
  });
});
