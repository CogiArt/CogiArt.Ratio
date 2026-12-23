// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps a repeating Enter out of an editor that takes the focus from a button (it would type new lines into it). Buttons are guarded by
 * the library's kcRefuseHeldKey, which leaves a textarea its line breaks.
 * @param event - The keydown on the editor
 */
import { ENTER_KEY } from '../../domain/constants/run.constants';

export function refuseHeldEnter(event: KeyboardEvent): void {
  if (event.repeat && event.key === ENTER_KEY) {
    event.preventDefault();
  }
}
