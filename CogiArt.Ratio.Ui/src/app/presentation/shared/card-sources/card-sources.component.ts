// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One line of a confirmation card: the places its arguments may contain text from (connections as the owner named them, the date of a
 * source when Ratio read one, pasted text). It names what was read, not that it is in the arguments.
 * @param sources - What had been read or pasted before the call was asked for
 */
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { SOURCE_SEPARATOR } from '../../../domain/constants/confirm.constants';
import { formatSourceDate } from '../../../domain/helpers/source-date.helper';
import { CardSources } from '../../../domain/models/runs/card-sources.interface';
import { uiLanguage } from '../ui-language.helper';

@Component({
  selector: 'ratio-card-sources',
  imports: [TranslateModule],
  templateUrl: './card-sources.component.html',
  styleUrl: './card-sources.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CardSourcesComponent {
  private readonly language = uiLanguage();

  readonly sources = input.required<CardSources>();
  readonly separator = SOURCE_SEPARATOR;
  readonly entries = computed(() => {
    const language = this.language();
    return this.sources().connections.map(({ connection, date }) => ({
      connection,
      date: date === null ? null : formatSourceDate(date, language),
    }));
  });
}
