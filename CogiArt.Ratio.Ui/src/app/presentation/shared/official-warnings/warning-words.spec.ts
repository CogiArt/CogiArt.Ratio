// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import de from '../../../../i18n/de.json';
import en from '../../../../i18n/en.json';
import fr from '../../../../i18n/fr.json';
import it_ from '../../../../i18n/it.json';
import libraryDe from '../../../../../../common/CogiArt.Common/CogiArt.Common.Ui/src/mcp-client/i18n/de.json';
import libraryEn from '../../../../../../common/CogiArt.Common/CogiArt.Common.Ui/src/mcp-client/i18n/en.json';
import libraryFr from '../../../../../../common/CogiArt.Common/CogiArt.Common.Ui/src/mcp-client/i18n/fr.json';
import libraryIt from '../../../../../../common/CogiArt.Common/CogiArt.Common.Ui/src/mcp-client/i18n/it.json';
import { spokenAnswer, spokenCards } from '../../../domain/helpers/spoken-words.helper';
import { answeredRun, RUN_A, waitingRun } from '../../../testing/run-fixtures.testing';
import { officialWarning, warningLine } from '../../../testing/warning-fixtures.testing';

const translator = (catalogue: Record<string, string>) => (key: string, params?: Readonly<Record<string, string>>) =>
  Object.entries(params ?? {}).reduce((text, [name, value]) => text.replaceAll(`{{${name}}}`, value), catalogue[key]);

describe('the words about official warnings', () => {
  it.each([
    [de, libraryDe],
    [en, libraryEn],
    [fr, libraryFr],
    [it_, libraryIt],
  ])('names the setting and its section in the words the settings page uses', (words, library) => {
    const hint = words['ratio.confirm.plain.visus-warnings.hint'];

    expect(hint).toContain(library['mcp-client.policy.allowed']);
    expect(hint).toContain(words['ratio.settings.section.mcp-client']);
    expect(hint).toContain(words['ratio.tool.get_warnings']);
  });

  it.each([
    ['de', de],
    ['en', en],
    ['fr', fr],
    ['it', it_],
  ])('speaks the time without an ordinal point that would cut a sentence (%s)', (language, words) => {
    const run = { ...answeredRun(RUN_A, 1, ''), calls: [warningLine('WarningsFound', [officialWarning()]), warningLine('WarningsNone', [], 2)] };

    const said = spokenAnswer(run, translator(words), language) as string;

    expect(said).toMatch(/19:11|07:11/);
    expect(said).not.toMatch(/\d\.\s\p{L}+\s\d{1,2}:/u);
    expect(said).not.toContain('30');
    expect(said).not.toContain('al mercoledì');
  });

  it('reads the card aloud with what is read, where it goes and that nothing changes', () => {
    const run = waitingRun(RUN_A, 1);
    const card = { ...run.pending[0], plain: { template: 'VisusWarnings' as const, text: '', form: null, orderId: null } };

    const said = spokenCards([card], translator(de));

    expect(said).toContain('Darf ich in Visus die Unwetterwarnungen für deinen Ort lesen?');
    expect(said).toContain('Er geht nicht an deinen KI-Anbieter. Geändert wird nichts.');
    expect(said).not.toContain('Erlaubt');
  });

  it('reads the warnings aloud with the weekday and without pointing to a place on the page', () => {
    const run = { ...answeredRun(RUN_A, 1, ''), calls: [warningLine('WarningsFound', [officialWarning()])] };

    expect(spokenAnswer(run, translator(de), 'de')).toBe(
      'Für deinen Ort in Visus liegt 1 Warnung vor (Stand Mittwoch, 19:11). Starker Schneefall, Stufe 3. Der amtliche Text steht am Bildschirm.',
    );
  });
});
