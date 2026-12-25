// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The state of the search by meaning, as the server answers it.
 * @param state - 'Ready' when the vector tables can be used; any other value means they cannot
 * @param modelAvailable - Whether an embedding model can compute vectors
 */
export interface MemorySearch {
  readonly state: string;
  readonly modelAvailable: boolean;
}
