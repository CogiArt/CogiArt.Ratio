// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A waiting call in plain words: what happens in which app, what it does to others, and the content passed on. Every sentence is a
 * fixed text; the values come from the stored arguments and stand only inside their own boxes, shown as text. A long content is cut
 * with a visible button that says how much is left.
 * @param app - The connection (app) as the owner named it
 * @param plain - The plain part of the stored arguments
 * @param resized - Emits when the owner makes the card taller or shorter, so the log holds its buttons
 */
import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import {
  CONFIRMATION_FORM_KEYS,
  CONFIRMATION_NO_FORM_KEY,
  CONFIRMATION_TEMPLATE_KEYS,
  SEARCH_TEMPLATE,
  WARNINGS_TEMPLATE,
  PREVIEW_MAX_CHARS,
  PREVIEW_MAX_LINES,
} from '../../../domain/constants/confirm.constants';
import { previewOf } from '../../../domain/helpers/preview-text.helper';
import { ConfirmationPlain } from '../../../domain/models/runs/confirmation-plain.interface';

@Component({
  selector: 'ratio-confirm-plain',
  imports: [TranslateModule],
  templateUrl: './confirm-plain.component.html',
  styleUrl: './confirm-plain.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConfirmPlainComponent {
  readonly app = input.required<string>();
  readonly plain = input.required<ConfirmationPlain>();
  readonly resized = output<void>();
  readonly expanded = signal(false);
  readonly keys = computed(() => CONFIRMATION_TEMPLATE_KEYS[this.plain().template]);
  readonly preview = computed(() => previewOf(this.plain().text, PREVIEW_MAX_LINES, PREVIEW_MAX_CHARS));
  readonly formKey = computed(() => CONFIRMATION_FORM_KEYS[this.plain().form ?? ''] ?? CONFIRMATION_NO_FORM_KEY);
  readonly search = computed(() => this.plain().template === SEARCH_TEMPLATE);
  readonly warnings = computed(() => this.plain().template === WARNINGS_TEMPLATE);
  readonly takesForm = computed(() => this.plain().orderId === null);

  toggle(): void {
    this.expanded.update((expanded) => !expanded);
    this.resized.emit();
  }
}
