// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The notice before the first spoken conversation on a device: what the mode hears and sends, with a button that begins it and one
 * that leaves it. Escape counts as leaving; the focus goes to the leaving button when the notice appears.
 * @param compact - True in the client's bar window, which is one bar high: the text scrolls beside the two buttons
 * @param accepted - The owner began the conversation; emitted inside the click, so the page may open the audio there
 * @param dismissed - The owner left the notice
 */
import { afterNextRender, ChangeDetectionStrategy, Component, ElementRef, input, output, signal, viewChild } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';

@Component({
  selector: 'ratio-conversation-notice',
  imports: [TranslateModule],
  templateUrl: './conversation-notice.component.html',
  styleUrl: './conversation-notice.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.ratio-notice-compact]': 'compact()', '(keydown.escape)': 'leave($event)', '(window:resize)': 'measure()' },
})
export class ConversationNoticeComponent {
  private readonly cancel = viewChild.required<ElementRef<HTMLButtonElement>>('cancelButton');
  private readonly text = viewChild.required<ElementRef<HTMLParagraphElement>>('text');
  readonly more = signal(false);
  readonly compact = input(false);
  readonly accepted = output<void>();
  readonly dismissed = output<void>();

  constructor() {
    afterNextRender(() => {
      this.cancel().nativeElement.focus();
      this.measure();
    });
  }

  measure(): void {
    const { scrollHeight, clientHeight, scrollTop } = this.text().nativeElement;
    this.more.set(scrollHeight - clientHeight - scrollTop >= 1);
  }

  leave(event: Event): void {
    event.stopPropagation();
    this.dismissed.emit();
  }
}
