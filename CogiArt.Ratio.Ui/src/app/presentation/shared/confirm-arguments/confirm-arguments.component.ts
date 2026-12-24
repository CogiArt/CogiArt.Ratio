// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The exact stored arguments of a waiting call, never parsed or cut in the page: a box of limited height. While the box hides a part,
 * it says so and offers to show all; the measure is taken from the rendered box, again when its text or the width of the log changes and
 * when the Details around it are opened. No size observer of its own: the log keeps the only one.
 * @param text - The stored argument string
 * @param availableWidth - The width the log's own size observer measured; a change means the text wraps anew
 * @param resized - Emits when the card gets taller or shorter, so the log holds its buttons
 * @param pendingId - The waiting call the arguments belong to, by which the log finds the box of a card
 * @param cut - True while the box hides a part, or would without "show all"
 * @param expanded - True after the owner asked for all of it
 * @param measured - True once the box was laid out and measured
 * @param shownAll - True once the owner asked for all of it, also after collapsing it again
 * @param readable - True when all of it is or was in sight: measured and nothing hidden, or shown in full once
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
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';

@Component({
  selector: 'ratio-confirm-arguments',
  imports: [TranslateModule],
  templateUrl: './confirm-arguments.component.html',
  styleUrl: './confirm-arguments.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConfirmArgumentsComponent {
  private readonly box = viewChild.required<ElementRef<HTMLElement>>('box');

  readonly text = input.required<string>();
  readonly availableWidth = input(0);
  readonly pendingId = input('');
  readonly resized = output<void>();
  readonly cut = signal(false);
  readonly expanded = signal(false);
  readonly measured = signal(false);
  readonly shownAll = signal(false);
  readonly readable = computed(() => this.measured() && (!this.cut() || this.shownAll()));

  constructor() {
    afterRenderEffect(() => {
      this.text();
      this.availableWidth();
      this.measure();
    });
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    const destroyRef = inject(DestroyRef);
    afterNextRender(() => {
      const details = host.closest('details');
      const measure = () => this.measure();
      details?.addEventListener('toggle', measure);
      destroyRef.onDestroy(() => details?.removeEventListener('toggle', measure));
    });
  }

  toggle(): void {
    this.expanded.update((expanded) => !expanded);
    if (this.expanded()) {
      this.shownAll.set(true);
    }

    this.resized.emit();
  }

  measure(): void {
    const { scrollHeight, clientHeight } = this.box().nativeElement;
    if (clientHeight === 0) {
      return;
    }

    const cut = scrollHeight > clientHeight;
    if (!this.expanded() && cut !== this.cut()) {
      this.cut.set(cut);
      this.resized.emit();
    }

    this.measured.set(true);
  }
}
