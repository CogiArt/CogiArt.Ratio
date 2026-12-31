// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { missingAppKeys } from '@cogiart/common/appearance';
import { missingRequiredAppKeys, TranslationCatalogue } from '@cogiart/common/core';
import { LLM_REQUIRED_APP_KEYS } from '@cogiart/common/llm';
import { MCP_CLIENT_OPTIONAL_APP_KEYS, MCP_CLIENT_REQUIRED_APP_KEYS } from '@cogiart/common/mcp-client';
import { SPEECH_REQUIRED_APP_KEYS } from '@cogiart/common/speech';
import deTexts from './de.json';
import enTexts from './en.json';
import frTexts from './fr.json';
import itTexts from './it.json';

const CATALOGUES: Readonly<Record<string, TranslationCatalogue>> = { de: deTexts, en: enTexts, fr: frTexts, it: itTexts };
const TASK_LABEL_KEYS: readonly string[] = ['ratio.task.memory-pass', 'ratio.task.orchestration', 'ratio.task.summary'];
const LANGUAGES = Object.keys(CATALOGUES).map((language) => [language]);

describe('Ratio language files', () => {
  it.each(LANGUAGES)('%s brings every text the appearance card needs from the app', (language) => {
    expect(missingAppKeys(CATALOGUES[language])).toEqual([]);
  });

  it.each(LANGUAGES)('%s brings every text the LLM section needs and the labels of the three tasks', (language) => {
    expect(missingRequiredAppKeys(CATALOGUES[language], [...LLM_REQUIRED_APP_KEYS, ...TASK_LABEL_KEYS])).toEqual([]);
  });

  it.each(LANGUAGES)('%s brings every text the McpClient cards need, the optional connection hint included', (language) => {
    expect(missingRequiredAppKeys(CATALOGUES[language], [...MCP_CLIENT_REQUIRED_APP_KEYS, ...MCP_CLIENT_OPTIONAL_APP_KEYS])).toEqual([]);
  });

  it.each(LANGUAGES)('%s brings every text the speech cards need and the name of the speech section', (language) => {
    expect(missingRequiredAppKeys(CATALOGUES[language], [...SPEECH_REQUIRED_APP_KEYS, 'ratio.settings.section.speech'])).toEqual([]);
  });

  it.each(LANGUAGES)('%s asks at the memory cap which item can go and names the memory page', (language) => {
    const catalogue = CATALOGUES[language];
    for (const key of ['ratio.memory.cap-reached', 'ratio.memory.error.full']) {
      expect(catalogue[key], key).toContain('?');
      expect(catalogue[key], key).toContain(catalogue['ratio.nav.memory']);
    }
  });

  it('German memory texts say Gedächtnis, never Speicher', () => {
    const offending = Object.entries(deTexts).filter(([key, text]) => key.startsWith('ratio.memory.') && /\bSpeicher\b/.test(text));

    expect(offending).toEqual([]);
  });

  it('French memory texts use one apostrophe style, the typographic one the file uses', () => {
    const memoryTexts = Object.entries(frTexts).filter(([key]) => key.startsWith('ratio.memory.'));

    expect(memoryTexts.filter(([, text]) => text.includes("'"))).toEqual([]);
    expect(Object.values(frTexts).filter((text) => text.includes("'"))).toEqual([]);
  });

  it.each(LANGUAGES)('%s has a full-memory text for the memory page that asks which item can go and does not point to the memory page', (language) => {
    const catalogue = CATALOGUES[language];
    const text = catalogue['ratio.memory.error.full-on-page'];

    expect(text).toContain('?');
    const pageName = catalogue['ratio.nav.memory'].toLowerCase();
    const mentions = (value: string) => value.toLowerCase().split(pageName).length - 1;
    expect(mentions(text)).toBe(mentions(catalogue['ratio.memory.error.full']) - 1);
  });

  it.each([
    ['de', 'Der Vorschlag entfällt, weil sich die Vorgabe inzwischen geändert hat.'],
    ['en', 'This proposal no longer applies because the item has changed in the meantime.'],
    ['fr', 'Cette proposition n’est plus valable, car la consigne a changé entre-temps.'],
    ['it', 'Questa proposta decade perché l’indicazione è cambiata nel frattempo.'],
  ])('%s says that a change proposal lapses when its item changed meanwhile', (language, text) => {
    expect(CATALOGUES[language]['ratio.memory.error.replaced-changed']).toBe(text);
  });

  it.each([
    ['de', 'Deinen Befehl konnte ich nicht vermerken.'],
    ['en', 'I could not note your command.'],
    ['fr', 'Je n’ai pas pu noter votre commande.'],
    ['it', 'Non ho potuto annotare il tuo comando.'],
  ])('%s tells the owner that a command could not be noted', (language, text) => {
    expect(CATALOGUES[language]['ratio.memory.command-discarded']).toBe(text);
  });

  it.each([
    ['de', 'Ich konnte nicht prüfen, ob ich mir hier etwas merken soll; gemerkt habe ich nichts. War dir das wichtig, sag es bitte noch einmal.', 'Daraus habe ich mir etwas gemerkt: «{{text}}»'],
    ['en', 'I could not check whether I should remember something here; I have not remembered anything. If it mattered to you, please say it again.', 'I remembered something from this: “{{text}}”'],
    ['fr', 'Je n’ai pas pu vérifier si je devais retenir quelque chose ici ; je n’ai rien retenu. Si c’était important pour vous, veuillez le redire.', 'J’en ai retenu quelque chose : « {{text}} »'],
    ['it', 'Non ho potuto controllare se qui dovevo ricordare qualcosa; non ho ricordato nulla. Se per te era importante, ripetilo per favore.', 'Da questo ho ricordato qualcosa: «{{text}}»'],
  ])('%s says that nothing could be checked, and that something of a sentence was remembered', (language, failed, from) => {
    expect(CATALOGUES[language]['ratio.memory.check-failed']).toBe(failed);
    expect(CATALOGUES[language]['ratio.memory.saved-from']).toBe(from);
  });

  it.each([
    ['de', '1 bis 8, je 2 bis 40 Zeichen, durch Komma getrennt'],
    ['en', '1 to 8, each 2 to 40 characters, separated by commas'],
    ['fr', '1 à 8, chacun de 2 à 40 caractères, séparés par des virgules'],
    ['it', 'da 1 a 8, ciascuna di 2–40 caratteri, separate da virgole'],
  ])('%s states the keyword limits in the hint', (language, text) => {
    expect(CATALOGUES[language]['ratio.memory.keywords.hint']).toBe(text);
  });

  it.each(LANGUAGES)('%s has the two keyword limit messages and a keywords-invalid text that names the limits', (language) => {
    const catalogue = CATALOGUES[language];

    expect(catalogue['ratio.memory.keywords.too-many']).toContain('8');
    expect(catalogue['ratio.memory.keywords.bad-keyword']).toContain('40');
    expect(catalogue['ratio.memory.error.keywords-invalid']).toContain('8');
    expect(catalogue['ratio.memory.error.keywords-invalid']).toContain('40');
  });

  it.each(LANGUAGES)('%s names the kind in the per-kind line of a kind without proposals', (language) => {
    expect(CATALOGUES[language]['ratio.memory.page.kept-share-kind-none']).toContain('{{kind}}');
  });

  it.each([
    ['de', 'Vorgeschlagen {{proposed}}, übernommen {{kept}}, abgelehnt {{rejected}}, abgelaufen {{expired}}', 'Du hast {{percent}} % der abgeschlossenen Vorschläge übernommen', '{{kind}}: {{percent}} % übernommen'],
    ['en', 'Proposed {{proposed}}, kept {{kept}}, rejected {{rejected}}, expired {{expired}}', 'Kept {{percent}} % of the closed proposals', '{{kind}}: {{percent}} % kept'],
    ['fr', 'Proposées {{proposed}}, conservées {{kept}}, refusées {{rejected}}, expirées {{expired}}', '{{percent}} % des propositions closes conservées', '{{kind}} : {{percent}} % conservées'],
    ['it', 'Proposte {{proposed}}, tenute {{kept}}, rifiutate {{rejected}}, scadute {{expired}}', 'Tenuto il {{percent}} % delle proposte concluse', '{{kind}}: {{percent}} % tenute'],
  ])('%s says kept the same way in the counts, the total share and the per-kind share', (language, counts, share, kindShare) => {
    const catalogue = CATALOGUES[language];

    expect(catalogue['ratio.memory.page.counts']).toBe(counts);
    expect(catalogue['ratio.memory.page.kept-share']).toBe(share);
    expect(catalogue['ratio.memory.page.kept-share-kind']).toBe(kindShare);
  });

  it.each([
    ['de', 'Anteil übernommener Vorschläge je Art'],
    ['en', 'Share of kept proposals by kind'],
    ['fr', 'Part des propositions conservées par type'],
    ['it', 'Quota di proposte tenute per tipo'],
  ])('%s labels the block of the per-kind shares', (language, text) => {
    expect(CATALOGUES[language]['ratio.memory.page.kept-share-kinds-label']).toBe(text);
  });

  it.each([
    ['de', 'Ziehe, um die Leiste zu verschieben'],
    ['en', 'Drag to move the bar'],
    ['fr', 'Faites glisser pour déplacer la barre'],
    ['it', 'Trascina per spostare la barra'],
  ])('%s promises no arrow keys on the grip, which only drags', (language, text) => {
    expect(CATALOGUES[language]['bar.grip-hint']).toBe(text);
  });

  it.each([
    ['de', 'Achtung: Wurde der Entwurf Wort für Wort gespeichert, ersetzt der Text unten das ganze Dokument', 'Rückfrage', 'nur ein Wunsch', 'Antwort auf seine Rückfrage', 'falls es einen gibt', 'Wartet ein Entwurf auf deine Freigabe'],
    ['en', 'Warning: if the draft was saved word for word, the text below replaces the whole document', 'ask a question', 'only a wish', 'the answer to its question', 'if there is one', 'If a draft waits for your release'],
    ['fr', 'Attention : si le brouillon a été enregistré mot pour mot, le texte ci-dessous remplace tout le document', 'poser une question', 'qu’un souhait', 'réponse à sa question', 's’il y en a un', 'Si un brouillon attend votre accord'],
    ['it', 'Attenzione: se la bozza è stata salvata parola per parola, il testo qui sotto sostituisce l’intero documento', 'fare una domanda', 'solo un desiderio', 'risposta alla sua domanda', 'se ce n’è una', 'Se una bozza aspetta il tuo via libera'],
  ])('%s warns first that a revision can replace the whole document, and says what else can happen', (language, warning, question, wish, answer, ifAny, ifWaiting) => {
    const catalogue = CATALOGUES[language];
    const revise = catalogue['ratio.confirm.plain.dictor-revise-draft.effect'];
    const create = catalogue['ratio.confirm.plain.dictor-draft.effect'];

    expect(revise.startsWith(warning)).toBe(true);
    expect(revise).toContain(question);
    expect(create).toContain(question);
    expect(create).toContain(wish);
    for (const clause of [answer, ifAny, ifWaiting]) {
      expect(revise).toContain(clause);
    }
    expect(catalogue['ratio.confirm.plain.dictor-save-draft.effect']).not.toContain(question);
  });

  it('have the same sorted keys in every language and no empty text', () => {
    const germanKeys = Object.keys(deTexts);
    expect(germanKeys).toEqual([...germanKeys].sort());
    for (const [language, catalogue] of Object.entries(CATALOGUES)) {
      expect(Object.keys(catalogue), language).toEqual(germanKeys);
      expect(Object.values(catalogue).filter((value) => !value.trim()), language).toEqual([]);
    }
  });

  it.each(LANGUAGES)('%s says in one short sentence that what a connected app delivers reaches the language model', (language) => {
    const catalogue = CATALOGUES[language];
    const short = catalogue['mcp-client.app.data-flow-short'];

    expect(short).toContain('Ratio');
    expect(short.length).toBeLessThan(160);
    expect(short.length).toBeLessThan(catalogue['mcp-client.app.data-flow'].length);
  });

  it('says on the memory page and in the privacy text that the oldest part of a very long conversation is left out', () => {
    const sentence = 'Deine Sätze und Ratios Antworten im laufenden Gespräch gehen ebenfalls mit; bei sehr langen Gesprächen fällt der älteste Teil weg.';
    for (const key of ['ratio.memory.page.send-all', 'ai-settings.provider.privacy']) {
      expect(CATALOGUES['de'][key], key).toContain(sentence);
      expect(CATALOGUES['de'][key], key).not.toContain('Gespräch gehen immer mit');
    }
  });

  it.each(Object.keys(CATALOGUES))('names the buttons of a supposed habit in its texts as they are written on them (%s)', (language) => {
    const text = (key: string) => CATALOGUES[language][`ratio.memory.habits.${key}`];

    expect(text('no-reason.hint')).toContain(text('no-reason.too-private'));
    for (const button of ['no-reason.not-right', 'no-reason.not-wanted', 'no-reason.too-private', 'reading.delete']) {
      expect(text('reading.off-explanation'), button).toContain(text(button));
    }
  });

  it('says before the weekly reading is switched on what the owner decided, word for word in German, also in the privacy text', () => {
    const explanation =
      'Ist das eingeschaltet, schickt Ratio höchstens einmal pro Woche deine eigenen Nachrichten, die du seit dem Einschalten geschrieben hast, noch einmal an das KI-Modell, das für das Gedächtnis eingestellt ist. Es sucht darin Dinge, die nach längerer Zeit wiederkommen, zum Beispiel jedes Jahr, und fragt dich, ob es sie sich merken darf. Damit es nichts doppelt fragt, gehen dann auch deine gespeicherten Projekte und frühere Vermutungen mit, ausser Einträgen aus eingefügtem Text. Eingefügter Text geht nicht mit, auch keine Antworten und keine Mails. Auch Nachrichten über Gesundheit, Glaube, Politik, Liebesleben, Herkunft oder Geldsorgen werden mitgeschickt; Ratio soll daraus aber keine Vermutung speichern. Gemerkt wird nur, was du bestätigst. Lehnst du etwas ab, behält Ratio das Stichwort 92 Tage, bei längerer Aufbewahrung so lange wie deine Gespräche, damit es nicht wieder fragt. Es bleibt auch, wenn du das Gespräch löschst. Mit «Alle Vermutungen löschen» geht es sofort weg.';
    const off = 'Schaltest du es aus, liest Ratio nicht mehr und bietet an, alle Vermutungen zu löschen.';
    const german = CATALOGUES['de'];

    expect(german['ratio.memory.weekly.explanation']).toBe(explanation);
    expect(german['ratio.memory.weekly.off-explanation']).toBe(off);
    for (const [language, catalogue] of Object.entries(CATALOGUES)) {
      expect(catalogue['ratio.memory.weekly.explanation'], language).toContain(catalogue['ratio.memory.weekly.delete']);
    }
    expect(german['ai-settings.provider.privacy']).toContain(`${explanation} ${off}`);
    for (const key of ['ratio.memory.page.send-all', 'ai-settings.provider.privacy']) {
      expect(german[key], key).toContain(
        'geht nicht als Eintrag mit. Ausnahme ist die wöchentliche Lesung, wenn du sie einschaltest: Dort gehen frühere Vermutungen mit, damit Ratio nichts doppelt fragt.',
      );
    }
    for (const [language, catalogue] of Object.entries(CATALOGUES)) {
      expect(catalogue['ai-settings.provider.privacy'], language).toContain(catalogue['ratio.memory.weekly.explanation']);
    }
  });
});
