// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One line of a confirmation card: the places its arguments may contain text from (connections as the owner named them, the date of a
 * source when Ratio read one, pasted text). It names what was read, not that it is in the arguments.
 * @param sources - What had been read or pasted before the call was asked for
 */
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { SOURCE_DATED_KEY, SOURCE_PASTED_KEY, SOURCE_REMEMBERED_PASTED_KEY, SOURCES_PLACEHOLDER } from '../../../domain/constants/confirm.constants';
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
  /** The places as one enumeration of the language ("A, B and C"), each place its own marked part. */
  readonly parts = computed(() => {
    const language = this.language();
    const { connections, pastedText, rememberedPastedText } = this.sources();
    const entries: { key: string | null; params: { app?: string; date?: string } }[] = connections.map(({ connection, date }) => ({
      key: date === null ? null : SOURCE_DATED_KEY,
      params: date === null ? { app: connection } : { app: connection, date: formatSourceDate(date, language) },
    }));
    if (pastedText) entries.push({ key: SOURCE_PASTED_KEY, params: {} });
    if (rememberedPastedText) entries.push({ key: SOURCE_REMEMBERED_PASTED_KEY, params: {} });
    return new Intl.ListFormat(language, { type: 'conjunction' })
      .formatToParts(entries.map((_, index) => String(index)))
      .map((part) => ({ entry: part.type === 'element' ? entries[Number(part.value)] : null, literal: part.value }));
  });

  /** The translated sentence on both sides of the place where the list stands. */
  around(sentence: string): { before: string; after: string } {
    const [before, after = ''] = sentence.split(SOURCES_PLACEHOLDER);
    return { before, after };
  }
}
