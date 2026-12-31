// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What would go out for help with a line, before anything does: the text word for word, what Ratio asks for along with it, Send and
 * Cancel. Shows only; the page sends.
 * @param preview - The line and the text
 * @param blocked - True while Ratio works: Send is locked and a line says why
 * @param sending - True while this preview's own send is on its way: Cancel is locked
 * @param shown - False while the conversation is not on screen; a preview takes the focus once, when it is first seen
 * @param send - The owner said Send
 * @param cancelled - The owner said Cancel; Escape inside the preview says the same
 */
import { afterNextRender, ChangeDetectionStrategy, Component, effect, ElementRef, inject, Injector, input, output, viewChild } from '@angular/core';
import { KcRefuseHeldKeyDirective } from '@cogiart/common/core';
import { TranslateModule } from '@ngx-translate/core';
import { HelpPreview } from '../../../../domain/models/promises/help-preview.interface';

@Component({
  selector: 'ratio-help-preview',
  imports: [TranslateModule, KcRefuseHeldKeyDirective],
  templateUrl: './help-preview.component.html',
  styleUrl: './help-preview.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(keydown.escape)': 'onEscape($event)' },
})
export class HelpPreviewComponent {
  private readonly injector = inject(Injector);
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private focused: HelpPreview | null = null;

  readonly preview = input.required<HelpPreview>();
  readonly blocked = input(false);
  readonly sending = input(false);
  readonly shown = input(true);
  readonly send = output<void>();
  readonly cancelled = output<void>();

  constructor() {
    effect(() => {
      const preview = this.preview();
      if (!this.shown() || this.focused === preview) return;
      this.focused = preview;
      afterNextRender(() => this.heading().nativeElement.focus(), { injector: this.injector });
    });
  }

  protected onEscape(event: Event): void {
    const { isComposing, repeat } = event as KeyboardEvent;
    if (this.sending() || isComposing || repeat) return;
    event.preventDefault();
    event.stopPropagation();
    this.cancelled.emit();
  }

  // The second click of a double click (on Yes, or on one of these) is no press of its own. A key press counts no clicks.
  protected pressSend(event: MouseEvent): void {
    if (event.detail <= 1) this.send.emit();
  }

  protected pressCancel(event: MouseEvent): void {
    if (event.detail <= 1) this.cancelled.emit();
  }
}
