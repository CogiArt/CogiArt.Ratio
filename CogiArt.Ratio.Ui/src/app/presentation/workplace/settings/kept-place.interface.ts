// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The pressed command, the area that scrolls it, its distance from the top of the window before, and where the page was last scrolled to for it. */
export interface KeptPlace {
  readonly command: HTMLElement;
  readonly area: Element;
  readonly top: number;
  scrolledTo: number | null;
}
