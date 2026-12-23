// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { previewOf } from './preview-text.helper';

describe('the shortened view of a long text', () => {
  it('leaves a short text whole', () => {
    expect(previewOf('one\ntwo', 8, 500)).toEqual({ shown: 'one\ntwo', hidden: 0 });
  });

  it('cuts after the allowed lines and counts every character left out', () => {
    expect(previewOf('a\nb\nc\nd', 2, 500)).toEqual({ shown: 'a\nb', hidden: 4 });
  });

  it('cuts after the allowed characters without splitting one', () => {
    expect(previewOf('ab😀cd', 8, 3)).toEqual({ shown: 'ab😀', hidden: 2 });
  });
});
