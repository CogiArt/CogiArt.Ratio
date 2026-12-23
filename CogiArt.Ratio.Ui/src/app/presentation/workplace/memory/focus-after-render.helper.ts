// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Puts the focus on an element of a component once the next render has drawn it.
 * @param host - The component's host element
 * @param injector - The component's injector
 * @param selector - The CSS selector of the element inside the host
 */
import { afterNextRender, Injector } from '@angular/core';

export function focusAfterRender(host: HTMLElement, injector: Injector, selector: string): void {
  afterNextRender(() => host.querySelector<HTMLElement>(selector)?.focus(), { injector });
}
