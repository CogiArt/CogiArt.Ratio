// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Repeats a read every few seconds while hints about missing connections stand in a window that is seen, so a hint goes by itself once the
 * app was connected elsewhere, for example on the server. Needs an injection context and ends with it.
 * @param standing - True while a hint stands (or it is not known yet whether one does)
 * @param read - Reads the hints again; it must be a background read, so that waiting never keeps a session alive
 */
import { DOCUMENT, inject, Signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { EMPTY, filter, switchMap, timer } from 'rxjs';
import { PAGE_VISIBLE } from '../../domain/constants/bar-page.constants';
import { READINESS_RECHECK_MS } from '../../domain/constants/run.constants';

export function recheckWhile(standing: Signal<boolean>, read: () => void): void {
  const document = inject(DOCUMENT);
  toObservable(standing)
    .pipe(
      switchMap((stands) => (stands ? timer(READINESS_RECHECK_MS, READINESS_RECHECK_MS) : EMPTY)),
      filter(() => document.visibilityState === PAGE_VISIBLE),
      takeUntilDestroyed(),
    )
    .subscribe(() => read());
}
