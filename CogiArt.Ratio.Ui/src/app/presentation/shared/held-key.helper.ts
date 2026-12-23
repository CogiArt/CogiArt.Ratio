// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps a held key from acting on an element that only got the focus while the key was down: a repeating keydown is cancelled.
 * refuseHeldKey is for buttons that decide (Enter and Space click them), refuseHeldEnter for an editor that takes the focus from a
 * button (a repeating Enter would type new lines into it).
 * @param event - The keydown on the element
 */
import { BUTTON_ACTIVATION_KEYS, ENTER_KEY } from '../../domain/constants/run.constants';

export function refuseHeldKey(event: KeyboardEvent): void {
  refuseRepeat(event, BUTTON_ACTIVATION_KEYS);
}

export function refuseHeldEnter(event: KeyboardEvent): void {
  refuseRepeat(event, [ENTER_KEY]);
}

function refuseRepeat(event: KeyboardEvent, keys: readonly string[]): void {
  if (event.repeat && keys.includes(event.key)) {
    event.preventDefault();
  }
}
