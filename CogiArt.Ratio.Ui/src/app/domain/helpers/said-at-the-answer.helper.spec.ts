// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CallNotice } from '../models/runs/call-notice.interface';
import { DecisionTrace } from '../models/runs/decision-trace.interface';
import { RunView } from '../models/runs/run-view.interface';
import { withoutAllowedButNotRun, withoutSaidAtTheAnswer } from './said-at-the-answer.helper';

const run = (callNotices: CallNotice[]): RunView => ({ callNotices }) as unknown as RunView;
const failed = run([{ kind: 'NotReached', app: 'Dictor', tool: 'dictor_draft' }]);
const trace = (afterMessage: number, tool: string): DecisionTrace => ({ afterMessage, decision: 'Approve', app: 'Dictor', tool });

describe('said at the answer', () => {
  it('leaves out the line that an app did not answer only when the answer already says it for that app', () => {
    const notices = [
      { kind: 'NotReachable', app: 'Dictor' },
      { kind: 'NotReachable', app: 'Auditus' },
      { kind: 'Disabled', app: 'Dictor' },
    ] as const;

    expect(withoutSaidAtTheAnswer(notices, failed)).toEqual([notices[1], notices[2]]);
    expect(withoutSaidAtTheAnswer(notices, run([]))).toEqual(notices);
    expect(withoutSaidAtTheAnswer(notices, undefined)).toEqual(notices);
  });

  it('leaves out only the newest "allowed" of the call that did not run', () => {
    const earlier = trace(1, 'dictor_draft');
    const other = trace(3, 'dictor_save');
    const latest = trace(3, 'dictor_draft');

    expect(withoutAllowedButNotRun([earlier, other, latest], failed)).toEqual([earlier, other]);
    expect(withoutAllowedButNotRun([latest], run([{ kind: 'OutcomeUnknown', app: 'Dictor', tool: 'dictor_draft' }]))).toEqual([latest]);
  });
});
