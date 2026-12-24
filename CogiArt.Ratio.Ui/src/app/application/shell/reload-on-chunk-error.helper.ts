// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The library's reload after an update (kcReloadOnChunkError) for Ratio: what the composer holds counts as unsaved input for that
 * decision only, so the page then shows the library's message instead of loading by itself. While something is held, a "discard"
 * the owner gave for the input of another page does not cover it: the navigation is handed over under an id nobody answered for.
 * @param holds - For reportLostByReload: true while work would be lost by a reload; reads signals only. Call in an injection context
 * @param error - The router's navigation error
 */
import { DestroyRef, inject } from '@angular/core';
import { NavigationError } from '@angular/router';
import { kcReportUnsavedInput } from '@cogiart/common/core';
import { kcReloadOnChunkError } from '@cogiart/common/reload';
import { UNANSWERED_NAVIGATION_ID } from '../../domain/constants/reload.constants';
import { ReloadHeldWorkService } from './reload-held-work.service';

export function reportLostByReload(holds: () => boolean): void {
  const work = inject(ReloadHeldWorkService);
  inject(DestroyRef).onDestroy(work.watch(holds));
  kcReportUnsavedInput({ input: () => work.reloading() && holds() });
}

export function ratioReloadOnChunkError(error: NavigationError): void {
  const work = inject(ReloadHeldWorkService);
  const handedOver = work.holds() ? new NavigationError(UNANSWERED_NAVIGATION_ID, error.url, error.error) : error;
  work.reloading.set(true);
  try {
    kcReloadOnChunkError(handedOver);
  } finally {
    work.reloading.set(false);
  }
}
