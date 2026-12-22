// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps an Enter press the owner did not mean for this composer from reaching the field or a button in it: a repeating (held) Enter
 * always, and after hold() every plain Enter until a key release is seen or the key was quiet for ENTER_HOLD_MS (a held key whose
 * repeats arrive unmarked from another window keeps the hold alive). Listens in the capture phase of the host, so the event is
 * stopped and its default prevented before the field or a button sees it. Shift+Enter and composition keys pass.
 * @param host - The element whose Enter presses are guarded
 * @param document - Where the key release is heard
 * @param destroyRef - Removes the listeners
 */
import { DestroyRef } from '@angular/core';
import { ENTER_HOLD_MS, ENTER_KEY } from '../../../domain/constants/run.constants';

export class EnterSendGuard {
  private heldUntil = 0;

  constructor(host: HTMLElement, document: Document, destroyRef: DestroyRef) {
    const onKeyDown = (event: KeyboardEvent): void => this.onKeyDown(event);
    const onKeyUp = (event: KeyboardEvent): void => {
      if (event.key === ENTER_KEY) this.heldUntil = 0;
    };
    host.addEventListener('keydown', onKeyDown, true);
    document.addEventListener('keyup', onKeyUp, true);
    destroyRef.onDestroy(() => {
      host.removeEventListener('keydown', onKeyDown, true);
      document.removeEventListener('keyup', onKeyUp, true);
    });
  }

  hold(): void {
    this.heldUntil = Date.now() + ENTER_HOLD_MS;
  }

  private onKeyDown(event: KeyboardEvent): void {
    if (event.key !== ENTER_KEY || event.shiftKey || event.isComposing) return;
    const held = Date.now() < this.heldUntil;
    if (!held && !event.repeat) return;
    if (held) this.hold();
    event.preventDefault();
    event.stopPropagation();
  }
}
