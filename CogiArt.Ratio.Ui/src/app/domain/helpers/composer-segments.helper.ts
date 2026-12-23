// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The composer's segment rules: how a foreign text the field diverts becomes a pasted block while the owner's words before it keep the
 * kind of their own origins (the runs the frame delivers with the diversion; the page keeps no runs of its own), and the segments a message is sent with (the runs of the open draft last, each kind taken from its
 * origin only through segmentKindOfOrigin, neighbouring runs of one kind joined, blank segments dropped). The kind never comes from the text.
 * @param segments - The closed segments of the message, in order
 * @param beforeRuns - The runs of the owner's words before a pasted block, with their origins
 * @param live - The runs of the field right now, as the frame reports them
 * @param before - The text before the caret of a dictation the table maps to foreign; the runs whose text does not match count as foreign
 * @param pasted - The foreign text
 * @param runs - The runs of the open draft with their origins, as the bar's field reports them at send time
 * @param draft - The owner's open words in the input
 */
import { kcCutText, KcBarOrigin, KcBarRun } from '@cogiart/common/bar';
import { RequestSegment } from '../models/runs/request-segment.interface';
import { PASTED } from '../constants/run.constants';
import { segmentKindOfOrigin } from './segment-kind-of-origin.helper';

export function liveRunsBefore(live: readonly KcBarRun[], before: string): KcBarRun[] {
  const text = live.map((run) => run.text).join('');
  if (!text.startsWith(before)) {
    return before.length > 0 ? [{ origin: KcBarOrigin.FOREIGN, text: before }] : [];
  }

  const prefix: KcBarRun[] = [];
  let remaining = before.length;
  for (const run of live) {
    if (remaining <= 0) {
      break;
    }

    const piece = kcCutText(run.text, remaining);
    prefix.push({ origin: run.origin, text: piece });
    remaining -= Math.min(remaining, run.text.length);
  }

  return prefix;
}

export function withForeign(segments: readonly RequestSegment[], beforeRuns: readonly KcBarRun[], pasted: string): RequestSegment[] {
  const next = messageSegments(segments, beforeRuns);
  if (pasted.length > 0) {
    next.push({ kind: PASTED, text: pasted });
  }

  return next;
}

export function messageSegments(segments: readonly RequestSegment[], runs: readonly KcBarRun[]): RequestSegment[] {
  const open: RequestSegment[] = [];
  for (const run of runs) {
    const kind = segmentKindOfOrigin(run.origin);
    const last = open.at(-1);
    if (last !== undefined && last.kind === kind) {
      last.text += run.text;
    } else {
      open.push({ kind, text: run.text });
    }
  }

  return [...segments, ...open].filter((segment) => segment.text.trim().length > 0);
}

export function hasContent(segments: readonly RequestSegment[], draft: string): boolean {
  return draft.trim().length > 0 || segments.some((segment) => segment.text.trim().length > 0);
}
