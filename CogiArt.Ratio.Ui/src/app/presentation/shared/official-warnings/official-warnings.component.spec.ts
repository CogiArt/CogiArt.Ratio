// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import de from '../../../../i18n/de.json';
import en from '../../../../i18n/en.json';
import { CallLine } from '../../../domain/models/runs/call-line.interface';
import { officialWarning, WARNING_DESCRIPTION, warningLine } from '../../../testing/warning-fixtures.testing';
import { OfficialWarningsComponent } from './official-warnings.component';

/** The words MeteoAlarm prescribes on its page of terms, section 5 (last updated 15 March 2024, read on 31 December 2026). */
const PRESCRIBED =
  'Time delays between this website and the www.meteoalarm.org website are possible. For the most up-to-date awareness information ' +
  'as published by the participating National Meteorological and Hydrological Services, please refer to www.meteoalarm.org.';
const TRANSLATION =
  'Zeitverzögerungen zwischen dieser Seite und www.meteoalarm.org sind möglich. Die aktuellsten Warninformationen, wie sie die ' +
  'beteiligten nationalen Wetter- und Hydrologiedienste veröffentlichen, findest du auf www.meteoalarm.org.';

describe('the official warnings under their line', () => {
  function render(line: CallLine, language = 'de'): HTMLElement {
    TestBed.configureTestingModule({ imports: [OfficialWarningsComponent, TranslateModule.forRoot()] });
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation(language, de);
    translate.use(language);
    const fixture = TestBed.createComponent(OfficialWarningsComponent);
    fixture.componentRef.setInput('line', line);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  const text = (element: HTMLElement, selector: string): string =>
    element.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const links = (element: HTMLElement): (string | null)[] => [...element.querySelectorAll('a')].map((link) => link.getAttribute('href'));

  it('shows every part of a warning with the official words unchanged and as text only', () => {
    const element = render(warningLine('WarningsFound', [officialWarning()]));

    expect(text(element, 'h3')).toBe('Starker Schneefall');
    expect(element.querySelector('h3')?.getAttribute('lang')).toBe('de');
    expect(element.querySelector('.ratio-warning-description')?.textContent).toBe(WARNING_DESCRIPTION);
    expect(element.querySelector('img, b, strong')).toBeNull();
    expect(text(element, '.ratio-warning-possible')).toBe(de['ratio.warnings.possible']);
    expect(text(element, '.ratio-warning-level')).toBe('Stufe 3 (orange) auf der Skala von MeteoAlarm');
    expect(text(element, '.ratio-warning-region')).toBe('Gebiet: Erfundental');
    expect(text(element, '.ratio-warning-height')).toBe('Höhenbereich laut Quelle: ab 1200 m');
    expect(text(element, '.ratio-warning-valid')).toContain('31.12., 00:00');
    expect(text(element, '.ratio-warning-valid')).toContain('03.01., 00:00');
    expect(text(element, '.ratio-warning-issued')).toContain('30.12., 11:00');
    expect(text(element, '.ratio-warnings-stand')).toContain('30.12., 19:11');
    expect(text(element, '.ratio-warnings-source')).toContain('MeteoSchweiz via MeteoAlarm');
    expect(links(element)).toEqual(['https://meteoalarm.org']);
  });

  it.each([
    ['a warning', warningLine('WarningsFound', [officialWarning()])],
    ['an empty list', warningLine('WarningsNone', [])],
  ])('shows the prescribed notice word for word and marked as English, with its translation below, for %s', (_name, line) => {
    const element = render(line);

    expect(text(element, '.ratio-warnings-prescribed')).toBe(PRESCRIBED);
    expect(element.querySelector('.ratio-warnings-prescribed')?.getAttribute('lang')).toBe('en');
    expect(text(element, '.ratio-warnings-prescribed + .ratio-warnings-delay')).toBe(TRANSLATION);
  });

  it('shows the prescribed notice once on an English page', () => {
    const element = render(warningLine('WarningsNone', []), 'en');

    expect(text(element, '.ratio-warnings-prescribed')).toBe(PRESCRIBED);
    expect(element.querySelector('.ratio-warnings-delay')).toBeNull();
    expect(en['ratio.warnings.delay']).toBe(PRESCRIBED);
  });

  it('takes English when the language of the page has no words, and the first language when there is no English', () => {
    const english = render(warningLine('WarningsFound', [officialWarning({ level: null })]), 'fr');

    expect(text(english, 'h3')).toBe('Heavy snowfall');
    expect(text(english, '.ratio-warning-level')).toBe(de['ratio.warnings.level-missing']);
    TestBed.resetTestingModule();
    const only = render(warningLine('WarningsFound', [officialWarning({ texts: { it: { event: 'Neve', description: '' } } })]));

    expect(only.querySelector('h3')?.getAttribute('lang')).toBe('it');
  });

  it('shows the word of the source for a colour it does not know', () => {
    const element = render(warningLine('WarningsFound', [officialWarning({ colour: 'violet' })]));

    expect(text(element, '.ratio-warning-level')).toBe('Stufe 3 (violet) auf der Skala von MeteoAlarm');
  });

  it('shows no warning and no time line of its own for an empty list, only the source', () => {
    const element = render(warningLine('WarningsNone', []));

    expect(element.querySelector('article, .ratio-warnings-stand')).toBeNull();
    expect(links(element)).toEqual(['https://meteoalarm.org']);
  });

  it('names the official channels after a failed reading, without referrer', () => {
    const element = render(warningLine('WarningsFailed'));

    expect(links(element)).toEqual(['https://www.meteoschweiz.admin.ch', 'https://www.alert.swiss']);
    for (const link of element.querySelectorAll('a')) {
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(link.getAttribute('referrerpolicy')).toBe('no-referrer');
    }
  });

  it('adds nothing while the warnings load or no place is chosen', () => {
    expect(render(warningLine('WarningsLoading')).textContent?.trim()).toBe('');
  });
});
