// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface AppPage {
  /** The page's path in its app, before the entry's id. */
  prefix: string;
  /** What the whole path must look like. */
  pattern: RegExp;
  /** Where the app lies inside the page that shows several apps. */
  frameBase: string;
  /** The name the frame's chat window asks for the page with. */
  chatPage: string;
}
