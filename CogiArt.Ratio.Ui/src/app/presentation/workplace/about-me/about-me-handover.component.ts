// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The page <c>/conversations/:id/about-me</c>: reads the pre-fill of the conversation and hands it to the frame, which goes on to the
 * «Über mich» card. A conversation that is gone hands on just that. Nothing is shown and nothing is saved; without a frame that takes
 * it, and where the read fails otherwise, the page leads back to Ratio.
 */
import { HttpErrorResponse, HttpStatusCode } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { AboutMePrefillService } from '../../../application/about-me/about-me-prefill.service';
import { CONVERSATION_ID_PARAMETER } from '../../../domain/constants/about-me.constants';
import { RATIO_URL } from '../../../domain/constants/app-paths.constants';

@Component({
  selector: 'ratio-about-me-handover',
  template: '',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AboutMeHandoverComponent {
  constructor() {
    const outside = inject(KC_FRAME_OUTSIDE, { optional: true });
    const router = inject(Router);
    const id = inject(ActivatedRoute).snapshot.paramMap.get(CONVERSATION_ID_PARAMETER);
    const back = () => void router.navigateByUrl(RATIO_URL, { replaceUrl: true });
    if (!outside?.suggestAboutMe || !id) {
      back();
      return;
    }

    inject(AboutMePrefillService)
      .read(id)
      .pipe(takeUntilDestroyed(inject(DestroyRef)))
      .subscribe({
        next: (suggestion) => outside.suggestAboutMe?.(suggestion),
        error: (error: HttpErrorResponse) => {
          if (error.status === HttpStatusCode.NotFound) outside.suggestAboutMe?.({ gone: true });
          else back();
        },
      });
  }
}
