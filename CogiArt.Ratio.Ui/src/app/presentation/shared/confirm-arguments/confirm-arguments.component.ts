// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The exact stored arguments of a waiting call, never parsed or cut in the page: a box of limited height. While the box hides a part,
 * it says so and offers to show all; the measure is taken from the rendered box, again when its text or the width of the log changes and
 * when the Details around it are opened. No size observer of its own: the log keeps the only one.
 * @param text - The stored argument string
 * @param availableWidth - The width the log's own size observer measured; a change means the text wraps anew
 * @param resized - Emits when the card gets taller or shorter, so the log holds its buttons
 * @param cut - True while the box hides a part, or would without "show all"
 * @param expanded - True after the owner asked for all of it
 */
import {
  afterNextRender,
  afterRenderEffect,
  ChangeDetectionStrategy,
  Component,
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
  readonly resized = output<void>();
  readonly cut = signal(false);
  readonly expanded = signal(false);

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
    this.resized.emit();
  }

  protected measure(): void {
    const { scrollHeight, clientHeight } = this.box().nativeElement;
    if (this.expanded() || clientHeight === 0) {
      return;
    }

    const cut = scrollHeight > clientHeight;
    if (cut !== this.cut()) {
      this.cut.set(cut);
      this.resized.emit();
    }
  }
}
