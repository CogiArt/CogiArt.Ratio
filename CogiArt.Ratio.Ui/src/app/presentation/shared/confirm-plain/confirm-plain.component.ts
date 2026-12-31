// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A waiting call in plain words: what happens in which app, what it does to others, and the content passed on. Every sentence is a
 * fixed text; the values come from the stored arguments and stand only inside their own boxes, shown as text. A long content is cut,
 * with a sentence that says it goes on and how long it is, and a button that says how much is left.
 * @param app - The connection (app) as the owner named it
 * @param plain - The plain part of the stored arguments
 * @param resized - Emits when the owner makes the card taller or shorter, so the log holds its buttons
 */
import { RouterLink } from '@angular/router';
import { safeWebAddress } from '@cogiart/common/core';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { SETTINGS_URL } from '../../../domain/constants/app-paths.constants';
import { SettingsSection } from '../../../domain/constants/settings-sections.constants';
import { ChangeDetectionStrategy, Component, computed, input, output, signal, inject } from '@angular/core';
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

const TOOLS_SECTION: SettingsSection = 'mcp-client';

@Component({
  selector: 'ratio-confirm-plain',
  imports: [RouterLink, TranslateModule],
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
  readonly length = computed(() => Array.from(this.plain().text).length);
  readonly formKey = computed(() => CONFIRMATION_FORM_KEYS[this.plain().form ?? ''] ?? CONFIRMATION_NO_FORM_KEY);
  readonly search = computed(() => this.plain().template === SEARCH_TEMPLATE);
  private readonly outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  private readonly origin = safeWebAddress(this.outside?.ownAddress ?? null);
  /** Inside a frame around several apps the tools are allowed on Ratio's own page alone, so the link leads there. */
  protected readonly framed = this.outside !== null;
  protected readonly settingsUrl = SETTINGS_URL;
  protected readonly toolsQuery = { section: TOOLS_SECTION };
  protected readonly ownTools = this.origin === null ? null : `${this.origin}${SETTINGS_URL}?section=${TOOLS_SECTION}`;
  readonly warnings = computed(() => this.plain().template === WARNINGS_TEMPLATE);
  readonly takesForm = computed(() => this.plain().orderId === null);

  toggle(): void {
    this.expanded.update((expanded) => !expanded);
    this.resized.emit();
  }
}
