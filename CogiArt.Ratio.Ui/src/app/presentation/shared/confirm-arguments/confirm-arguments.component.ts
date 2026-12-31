// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The exact stored arguments of a waiting call, never parsed or cut in the page: a box of limited height. While the box hides a part,
 * it says that the text goes on and how long it is, and offers to show all; the measure is taken from the rendered box, again when its text or the width of the log changes and
 * when the Details around it are opened. No size observer of its own: the log keeps the only one. Showing all counts only once the
 * opened box was rendered and stood for the hold time of a card, so a double or held press that shuts it again counts for nothing; a
 * held key does nothing on the button. A new text starts over.
 * @param text - The stored argument string
 * @param availableWidth - The width the log's own size observer measured; a change means the text wraps anew
 * @param resized - Emits when the card gets taller or shorter, also when readable changes and the card's sentence about a resting Allow
 *   comes or goes after the first painted frame, so the log holds its buttons
 * @param pendingId - The waiting call the arguments belong to, by which the log finds the box of a card
 * @param cut - True while the box hides a part, or would without "show all"
 * @param expanded - True after the owner asked for all of it
 * @param measured - True once the box was laid out and measured
 * @param shownAll - True once "show all" stood open for the hold time, also after collapsing it again
 * @param readable - True when the box does not hide anything or "show all" stood open: it is about the box only, the log around it
 *   scrolls, so it does not say that everything was on screen
 */
import {
  afterNextRender,
  afterRenderEffect,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  Injector,
  input,
  linkedSignal,
  output,
  viewChild,
} from '@angular/core';
import { KcRefuseHeldKeyDirective } from '@cogiart/common/core';
import { TranslateModule } from '@ngx-translate/core';
import { CARD_HOLD_MS } from '../../../domain/constants/run.constants';

@Component({
  selector: 'ratio-confirm-arguments',
  imports: [TranslateModule, KcRefuseHeldKeyDirective],
  templateUrl: './confirm-arguments.component.html',
  styleUrl: './confirm-arguments.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConfirmArgumentsComponent {
  private readonly box = viewChild.required<ElementRef<HTMLElement>>('box');
  private readonly injector = inject(Injector);
  private standing: ReturnType<typeof setTimeout> | undefined;
  private onFirstRender = true;

  readonly text = input.required<string>();
  readonly length = computed(() => Array.from(this.text()).length);
  readonly availableWidth = input(0);
  readonly pendingId = input('');
  readonly resized = output<void>();
  readonly cut = linkedSignal({ source: this.text, computation: () => false });
  readonly expanded = linkedSignal({ source: this.text, computation: () => false });
  readonly measured = linkedSignal({ source: this.text, computation: () => false });
  readonly shownAll = linkedSignal({ source: this.text, computation: () => false });
  readonly readable = computed(() => this.measured() && (!this.cut() || this.shownAll()));

  constructor() {
    afterRenderEffect(() => {
      this.text();
      this.availableWidth();
      this.measure(this.onFirstRender);
      this.onFirstRender = false;
    });
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    const destroyRef = inject(DestroyRef);
    destroyRef.onDestroy(() => clearTimeout(this.standing));
    afterNextRender(() => {
      const details = host.closest('details');
      const measure = () => this.measure();
      details?.addEventListener('toggle', measure);
      destroyRef.onDestroy(() => details?.removeEventListener('toggle', measure));
    });
  }

  toggle(): void {
    this.expanded.update((expanded) => !expanded);
    clearTimeout(this.standing);
    if (this.expanded()) {
      this.countOnceStanding();
    }

    this.resized.emit();
  }

  measure(beforeFirstPaint = false): void {
    const { scrollHeight, clientHeight } = this.box().nativeElement;
    if (clientHeight === 0) {
      return;
    }

    const cut = scrollHeight > clientHeight;
    const cutChanged = !this.expanded() && cut !== this.cut();
    const wasReadable = this.readable();
    if (cutChanged) {
      this.cut.set(cut);
    }

    this.measured.set(true);
    if (cutChanged || (!beforeFirstPaint && this.readable() !== wasReadable)) {
      this.resized.emit();
    }
  }

  private countOnceStanding(): void {
    const text = this.text();
    const stillOpen = () => this.text() === text && this.expanded();
    afterNextRender(
      () => {
        if (!stillOpen()) {
          return;
        }

        clearTimeout(this.standing);
        this.standing = setTimeout(() => {
          if (stillOpen()) {
            this.markShownAll();
          }
        }, CARD_HOLD_MS);
      },
      { injector: this.injector },
    );
  }

  private markShownAll(): void {
    const wasReadable = this.readable();
    this.shownAll.set(true);
    if (this.readable() !== wasReadable) {
      this.resized.emit();
    }
  }
}
