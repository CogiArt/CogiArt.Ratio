// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The work of Ratio that survives a page switch but not a full reload, as the parts that hold it name it. It counts while the
 * chunk error handler asks (reloading) and when the app switcher is about to open another app (provideAppSwitchHold), so the leave guard, the section jump, the sign-out and the closing of the window never see it.
 * @param reloading - True while the chunk error handler decides whether the page may be loaded by itself
 * @param watch - Adds a predicate (signals only) and returns the function that removes it
 * @param holds - True while one of the predicates holds
 */
import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class ReloadHeldWorkService {
  private readonly predicates = new Set<() => boolean>();

  readonly reloading = signal(false);

  watch(predicate: () => boolean): () => void {
    this.predicates.add(predicate);
    return () => this.predicates.delete(predicate);
  }

  holds(): boolean {
    return [...this.predicates].some((predicate) => predicate());
  }
}
