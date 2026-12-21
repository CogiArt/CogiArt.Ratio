// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The request guard header Ratio's API requires on every write (X-Ratio-Request: 1) and the path prefix of the API the header is added to.
 */
export const REQUEST_GUARD_HEADER = 'X-Ratio-Request';
export const REQUEST_GUARD_HEADER_VALUE = '1';
export const API_PATH_PREFIX = '/api/';
