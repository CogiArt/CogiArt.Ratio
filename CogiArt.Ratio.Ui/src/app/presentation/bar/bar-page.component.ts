// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The bar page /bar: the Ratio bar alone (the request composer with the brain role icon and stripe, the microphone and the send button)
 * without header, footer, navigation or conversation, for the client shell that frames it. The owner writes or dictates a request and
 * sends it; the page starts the run through RunsService exactly like the main page does (the segments the composer emits, no earlier
 * run to continue), clears the composer once the request was accepted and shows one confirmation line with a link to the main page,
 * where the run appears in the conversation. The page does not poll and keeps no conversation. It owns its own composer, so the draft of
 * the main page is never touched. The page background is transparent (class on the html element while the page lives) and the field has
 * the focus when the page opens and after each send.
 * @param busy - True while the start request is on its way
 * @param errorKey - The i18n key of the last failure, or null
 * @param started - True after a request was accepted, until the next send
 */
import { ChangeDetectionStrategy, Component, DestroyRef, afterNextRender, computed, inject, Injector, signal, viewChild } from '@angular/core';
import { DOCUMENT } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { runErrorKey } from '../../application/runs/run-error-key.helper';
import { RunsService } from '../../application/runs/runs.service';
import { RATIO_URL } from '../../domain/constants/app-paths.constants';
import { BAR_PAGE_CLASS } from '../../domain/constants/bar-page.constants';
import { WORKING_KEY } from '../../domain/constants/run.constants';
import { RequestSegment } from '../../domain/models/runs/request-segment.interface';
import { RequestComposerComponent } from '../shared/request-composer/request-composer.component';

@Component({
  selector: 'ratio-bar-page',
  imports: [TranslateModule, RouterLink, RequestComposerComponent],
  templateUrl: './bar-page.component.html',
  styleUrl: './bar-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BarPageComponent {
  private readonly service = inject(RunsService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly composer = viewChild.required(RequestComposerComponent);

  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly started = signal(false);
  readonly activityKey = computed(() => (this.busy() ? WORKING_KEY : null));
  readonly ratioUrl = RATIO_URL;

  constructor() {
    const root = inject(DOCUMENT).documentElement;
    root.classList.add(BAR_PAGE_CLASS);
    this.destroyRef.onDestroy(() => root.classList.remove(BAR_PAGE_CLASS));
    afterNextRender(() => this.composer().focus());
  }

  send(segments: RequestSegment[]): void {
    this.busy.set(true);
    this.errorKey.set(null);
    this.started.set(false);
    this.service
      .start(segments, null)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.composer().clear();
          this.started.set(true);
          this.busy.set(false);
          afterNextRender(() => this.composer().focus(), { injector: this.injector });
        },
        error: (error: unknown) => {
          this.errorKey.set(runErrorKey(error));
          this.busy.set(false);
        },
      });
  }
}