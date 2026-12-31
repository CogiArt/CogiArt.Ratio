// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What stands under the fixed sentence of a warnings line: the official warnings exactly as received, shown as text, with their source
 * and time and the notice MeteoAlarm prescribes, or, after a failed reading, the official channels. It adds no advice and never says that there is no danger.
 * @param line - The line of the conversation
 */
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import {
  WARNING_COLOURS,
  WARNING_DISCLAIMER,
  WARNING_DISCLAIMER_LANGUAGE,
  WARNING_KEY_PREFIX,
  WARNING_MISSING_KEY,
  WARNINGS_FAILED,
  WARNINGS_FOUND,
} from '../../../domain/constants/warnings.constants';
import { warningTime, warningWords } from '../../../domain/helpers/official-warnings.helper';
import { CallLine } from '../../../domain/models/runs/call-line.interface';
import { OfficialWarning } from '../../../domain/models/runs/official-warning.interface';
import { uiLanguage } from '../ui-language.helper';

@Component({
  selector: 'ratio-official-warnings',
  imports: [TranslateModule],
  templateUrl: './official-warnings.component.html',
  styleUrl: './official-warnings.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OfficialWarningsComponent {
  private readonly language = uiLanguage();

  readonly line = input.required<CallLine>();

  protected readonly disclaimer = WARNING_DISCLAIMER;
  protected readonly disclaimerLanguage = WARNING_DISCLAIMER_LANGUAGE;
  protected readonly translated = computed(() => this.language().split('-')[0] !== WARNING_DISCLAIMER_LANGUAGE);
  protected readonly checked = computed(() => this.line().warnings ?? null);
  protected readonly failed = computed(() => this.line().kind === WARNINGS_FAILED);
  protected readonly found = computed(() => this.line().kind === WARNINGS_FOUND);

  protected shown(warning: OfficialWarning) {
    return warningWords(warning, this.language());
  }

  /** The key of a known colour, else the source's own word, which the translation hands back unchanged. */
  protected colourKey(warning: OfficialWarning): string {
    if (warning.colour === null) return WARNING_MISSING_KEY;
    return WARNING_COLOURS.has(warning.colour) ? `${WARNING_KEY_PREFIX}colour.${warning.colour}` : warning.colour;
  }

  protected heightKey(warning: OfficialWarning): string | null {
    if (warning.altitudeM !== null) {
      return `${WARNING_KEY_PREFIX}${warning.ceilingM !== null ? 'height' : 'height-from'}`;
    }
    return warning.ceilingM !== null ? `${WARNING_KEY_PREFIX}height-to` : null;
  }

  protected time(value: string): string {
    const view = this.checked();
    return view ? warningTime(value, view.timeZone, this.language()) : '';
  }
}
