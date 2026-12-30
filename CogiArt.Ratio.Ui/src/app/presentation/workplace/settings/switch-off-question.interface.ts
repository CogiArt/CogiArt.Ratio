// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the framed connections card asks about before it switches it off.
 * @param id - The connection or the tool
 * @param name - Its name as shown
 * @param route - The route that switches it off
 * @param command - The command that asked; the focus goes back to it on cancel
 */
export interface SwitchOffQuestion {
  readonly id: string;
  readonly name: string;
  readonly route: string;
  readonly command: HTMLElement;
}
