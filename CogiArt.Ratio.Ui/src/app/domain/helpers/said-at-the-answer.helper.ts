// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the newest answer already says is not said a second time: while the notice of a call that did not run stands at that
 * answer, the line above the conversation that the same app did not answer and the trace "allowed" of that call are left out.
 */
import { APPROVE, CALL_NO_ANSWER, CALL_NOT_REACHED, NOTICE_NOT_REACHABLE, NOT_RUN_NOTICES } from '../constants/run.constants';
import { ConnectionNotice } from '../models/runs/connection-notice.interface';
import { DecisionTrace } from '../models/runs/decision-trace.interface';
import { RunView } from '../models/runs/run-view.interface';

export function withoutSaidAtTheAnswer(notices: readonly ConnectionNotice[], run: RunView | undefined): readonly ConnectionNotice[] {
  if (run === undefined) return notices;
  const said = new Set([
    ...run.callNotices.filter((notice) => notice.kind === CALL_NOT_REACHED).map((notice) => notice.app),
    ...(run.calls ?? []).filter((line) => line.kind === CALL_NO_ANSWER || line.kind === CALL_NOT_REACHED).map((line) => line.app),
  ]);
  return notices.filter((notice) => notice.kind !== NOTICE_NOT_REACHABLE || !said.has(notice.app));
}

export function withoutAllowedButNotRun(traces: readonly DecisionTrace[], run: RunView): readonly DecisionTrace[] {
  const hidden = new Set(
    run.callNotices
      .filter((notice) => NOT_RUN_NOTICES.has(notice.kind))
      .map((notice) => [...traces].reverse().find((trace) => trace.decision === APPROVE && trace.app === notice.app && trace.tool === notice.tool)),
  );
  return traces.filter((trace) => !hidden.has(trace));
}
