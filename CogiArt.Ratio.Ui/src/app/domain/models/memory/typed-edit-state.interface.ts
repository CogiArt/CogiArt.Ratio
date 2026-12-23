// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a text editor saw before an input event: the selected range and, during a composition, the words around it at its start.
 */
export interface TypedEditState {
  readonly selection?: { readonly start: number; readonly end: number } | null;
  readonly composition?: { readonly before: string; readonly after: string } | null;
}
