// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The composer's segment rules: how a foreign text the field diverts becomes a pasted block while the owner's words before it keep the
 * kind of their own origins (what the page remembers as the runs of the field; if that memory does not match the text, the whole of the
 * words before count as foreign), and the segments a message is sent with (the runs of the open draft last, each kind taken from its
 * origin only through segmentKindOfOrigin, neighbouring runs of one kind joined, blank segments dropped). The kind never comes from the text.
 * @param segments - The closed segments of the message, in order
 * @param beforeRuns - The runs of the owner's words before a pasted block, with their origins
 * @param known - The runs of the field as the page last saw them, before the change
 * @param before - The text before the diverted foreign text
 * @param after - The text after the diverted foreign text
 * @param pasted - The foreign text
 * @param runs - The runs of the open draft with their origins, as the bar's field reports them at send time
 * @param draft - The owner's open words in the input
 */
import { KcBarOrigin, KcBarRun } from '@klacks/common/bar';
import { RequestSegment } from './request-segment.interface';
import { PASTED } from './run.constants';
import { segmentKindOfOrigin } from './segment-kind-of-origin.helper';

export function runsBefore(known: readonly KcBarRun[], before: string, after: string): KcBarRun[] {
  const text = known.map((run) => run.text).join('');
  if (!text.startsWith(before) || !text.endsWith(after) || text.length < before.length + after.length) {
    return before.length > 0 ? [{ origin: KcBarOrigin.FOREIGN, text: before }] : [];
  }

  const prefix: KcBarRun[] = [];
  let remaining = before.length;
  for (const run of known) {
    if (remaining <= 0) {
      break;
    }

    const piece = run.text.slice(0, remaining);
    prefix.push({ origin: run.origin, text: piece });
    remaining -= piece.length;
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
