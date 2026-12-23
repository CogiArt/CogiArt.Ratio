// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CARD_A, CARD_B, answeredRun, RUN_A, waitingRun } from '../../testing/run-fixtures.testing';
import { RunView } from '../models/runs/run-view.interface';
import { spokenAnswer, spokenCards } from './spoken-words.helper';

const translate = (key: string, params?: Readonly<Record<string, string>>) => (params ? `${key}(${Object.values(params).join(',')})` : key);

describe('what Ratio says aloud', () => {
  it('speaks only the last answer of the run, without a mark when it rests on the owner words alone', () => {
    const run: RunView = {
      ...answeredRun(RUN_A, 1),
      messages: [
        { role: 'Owner', text: 'q', segments: [] },
        { role: 'Assistant', text: 'thinking', segments: [] },
        { role: 'Assistant', text: 'The final answer.', segments: [] },
      ],
    };

    expect(spokenAnswer(run, translate)).toBe('The final answer.');
  });

  it('marks an answer that rests on foreign content before any word of it', () => {
    expect(spokenAnswer({ ...answeredRun(RUN_A, 1, 'Mail says hi.'), foreignContent: true }, translate)).toBe('ratio.voice.foreign Mail says hi.');
  });

  it('marks an answer when the server did not say whether it rests on foreign content', () => {
    expect(spokenAnswer({ ...answeredRun(RUN_A, 1, 'Mail says hi.'), foreignContent: undefined }, translate)).toBe('ratio.voice.foreign Mail says hi.');
  });

  it('says nothing for a run without an answer', () => {
    expect(spokenAnswer({ ...answeredRun(RUN_A, 1), messages: [{ role: 'Owner', text: 'q', segments: [] }] }, translate)).toBeNull();
    expect(spokenAnswer({ ...answeredRun(RUN_A, 1), status: 'Stopped' }, translate)).toBeNull();
    expect(spokenAnswer(waitingRun(RUN_A, 1), translate)).toBeNull();
  });

  it('announces a plain card only with the fixed sentences and the app name, never its content', () => {
    const run = waitingRun(RUN_A, 1);
    const card = {
      ...run.pending[0],
      arguments: '{"secret":"SECRET-ARGUMENT"}',
      toolName: 'SECRET-TOOL',
      title: 'SECRET-TITLE',
      plain: { template: 'DictorDraft' as const, text: 'SECRET-TEXT', form: null, orderId: null },
    };

    const words = spokenCards([card], translate);

    expect(words).toBe(
      'ratio.voice.waiting ratio.confirm.plain.dictor-draft.what(Dictor) ratio.confirm.plain.dictor-draft.effect(Dictor) ratio.voice.decide-on-screen',
    );
    expect(words).not.toContain('SECRET');
  });

  it('announces another call by its app only, and warns when an earlier call may have run', () => {
    const run = waitingRun(RUN_A, 1, CARD_A);
    const second = { ...run.pending[0], id: CARD_B, connectionName: 'Auditus', earlierCallMayHaveRun: true, toolName: 'SECRET-TOOL', arguments: 'SECRET' };

    const words = spokenCards([second], translate);

    expect(words).toBe('ratio.voice.waiting ratio.voice.waiting-call(Auditus) ratio.voice.earlier-may-have-run(Auditus) ratio.voice.decide-on-screen');
    expect(words).not.toContain('SECRET');
  });
});
