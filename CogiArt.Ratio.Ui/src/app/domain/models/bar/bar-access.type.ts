// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether the bar page can take a request, else why not.
 */
export type BarAccess = 'ready' | 'loading' | 'signed-out' | 'setup-required' | 'unreachable';
