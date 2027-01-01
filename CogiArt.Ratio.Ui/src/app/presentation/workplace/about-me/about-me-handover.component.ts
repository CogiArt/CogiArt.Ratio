// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The page <c>/conversations/:id/about-me</c>: reads the pre-fill of the conversation and hands it to the frame, which goes on to the
 * «Über mich» card. A conversation that is gone hands on just that. Only a loading line is shown while it reads. It saves nothing
 * itself: it marks the values to be saved by the card only when the owner clicked for it, never for a reload or a link. Without a frame that takes
 * it, where the frame does not take it, and where the read fails otherwise, the page leads back into the conversation.
 */
import { HttpErrorResponse, HttpStatusCode } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { KC_FRAME_OUTSIDE, KcAboutMeSuggestion } from '@cogiart/common/frame/outside';
import { forkJoin, map } from 'rxjs';
import { AboutMeClickService } from '../../../application/about-me/about-me-click.service';
import { AboutMePrefillService } from '../../../application/about-me/about-me-prefill.service';
import { CONVERSATION_ID_PARAMETER } from '../../../domain/constants/about-me.constants';
import { RATIO_URL } from '../../../domain/constants/app-paths.constants';
import { CONVERSATION_PARAMETER } from '../../../domain/constants/conversation.constants';

@Component({
  selector: 'ratio-about-me-handover',
  imports: [TranslateModule],
  template: `<p class="card-body" role="status">{{ 'ratio.bar.loading' | translate }}</p>`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AboutMeHandoverComponent {
  constructor() {
    const outside = inject(KC_FRAME_OUTSIDE, { optional: true });
    const router = inject(Router);
    const id = inject(ActivatedRoute).snapshot.paramMap.get(CONVERSATION_ID_PARAMETER);
    const back = () =>
      void router.navigateByUrl(id ? `${RATIO_URL}?${CONVERSATION_PARAMETER}=${encodeURIComponent(id)}` : RATIO_URL, { replaceUrl: true });
    // The frame says no where another app came to the front meanwhile: the page must not stay empty.
    const hand = (suggestion: KcAboutMeSuggestion) => {
      if (!outside?.suggestAboutMe?.(suggestion)) back();
    };
    if (!outside?.suggestAboutMe || !id) {
      back();
      return;
    }

    forkJoin([inject(AboutMePrefillService).read(id), inject(AboutMeClickService).take(id)])
      .pipe(
        map(([prefill, clicked]): KcAboutMeSuggestion => (clicked ? { ...prefill, save: true } : prefill)),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe({
        next: hand,
        error: (error: HttpErrorResponse) => {
          if (error.status === HttpStatusCode.NotFound) hand({ gone: true });
          else back();
        },
      });
  }
}
