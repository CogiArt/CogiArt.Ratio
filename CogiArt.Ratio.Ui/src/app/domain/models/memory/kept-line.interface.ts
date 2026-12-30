// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** What the page says after the owner kept something: the stored text, or, with fromSentence, the sentence something was remembered from. */
export interface KeptLine {
  text: string;
  fromSentence: boolean;
}
