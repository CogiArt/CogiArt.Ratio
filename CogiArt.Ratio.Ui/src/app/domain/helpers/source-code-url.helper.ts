// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The source code link offered under AGPL-3.0 section 13.
 * @param buildKey - The commit the running bundle was built from, or the mark of a development build
 */
import { DEV_BUILD_KEY, SOURCE_CODE_TREE_PATH, SOURCE_CODE_URL } from '../constants/source-code.constants';

export function toSourceCodeUrl(buildKey: string): string {
  return buildKey === DEV_BUILD_KEY ? SOURCE_CODE_URL : SOURCE_CODE_URL + SOURCE_CODE_TREE_PATH + buildKey;
}
