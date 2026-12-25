// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The model Ratio's assistant answers with today: whether one is usable, and its name. */
export interface AssistantModel {
  readonly configured: boolean;
  readonly modelName: string | null;
}
