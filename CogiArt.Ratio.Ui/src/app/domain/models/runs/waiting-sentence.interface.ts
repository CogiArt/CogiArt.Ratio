// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface WaitingSentence {
  key: string;
  params: Readonly<Record<string, string>>;
}
