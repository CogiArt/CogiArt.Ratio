// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type ConfirmationTemplate = 'DictorDraft' | 'DictorSaveDraft' | 'DictorReviseDraft';

export const CONFIRMATION_TEMPLATE_KEYS: Readonly<Record<ConfirmationTemplate, { what: string; effect: string; content: string }>> = {
  DictorDraft: {
    what: 'ratio.confirm.plain.dictor-draft.what',
    effect: 'ratio.confirm.plain.dictor-draft.effect',
    content: 'ratio.confirm.plain.dictor-draft.content',
  },
  DictorSaveDraft: {
    what: 'ratio.confirm.plain.dictor-save-draft.what',
    effect: 'ratio.confirm.plain.dictor-save-draft.effect',
    content: 'ratio.confirm.plain.dictor-save-draft.content',
  },
  DictorReviseDraft: {
    what: 'ratio.confirm.plain.dictor-revise-draft.what',
    effect: 'ratio.confirm.plain.dictor-revise-draft.effect',
    content: 'ratio.confirm.plain.dictor-revise-draft.content',
  },
};

export const CONFIRMATION_FORM_KEYS: Readonly<Record<string, string>> = {
  letter: 'ratio.confirm.form.letter',
  offer: 'ratio.confirm.form.offer',
  note: 'ratio.confirm.form.note',
  markdown: 'ratio.confirm.form.markdown',
  sheet: 'ratio.confirm.form.sheet',
  slides: 'ratio.confirm.form.slides',
};

export const CONFIRMATION_NO_FORM_KEY = 'ratio.confirm.form.not-named';
export const PREVIEW_MAX_LINES = 8;
export const PREVIEW_MAX_CHARS = 500;
export const SOURCES_PLACEHOLDER = '{{sources}}';
export const SOURCE_DATED_KEY = 'ratio.confirm.source-dated';
export const SOURCE_PASTED_KEY = 'ratio.confirm.source-pasted';
export const SOURCE_REMEMBERED_PASTED_KEY = 'ratio.confirm.source-remembered-pasted';
