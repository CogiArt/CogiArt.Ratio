// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the server says about the record of actions.
 * @param count - How many calls it holds
 * @param keptDays - How long one stays
 */
export interface ActionRecord {
  readonly count: number;
  readonly keptDays: number;
}
