// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a text another app handed over becomes in the composer. Strict: one pasted block, whatever it claims. With the origins kept:
 * only a hand-over the shell proved (provenOnThisPc exactly true) keeps the kind of each run by the rule 6 table (segmentKindOfOrigin:
 * Typed and Dictated are speech, anything else pasted); without that proof it is one pasted block too.
 * @param handOver - The runs, their joined text and the shell's proof flag
 * @param keepProvenOrigins - The policy (KEEP_PROVEN_HAND_OVER_ORIGINS)
 */
import { KcHandOver } from '@cogiart/common/bar';
import { PASTED } from '../constants/run.constants';
import { RequestSegment } from '../models/runs/request-segment.interface';
import { messageSegments } from './composer-segments.helper';

export function received(handOver: Pick<KcHandOver, 'runs' | 'text' | 'provenOnThisPc'>, keepProvenOrigins: boolean): RequestSegment[] {
  if (handOver.text.length === 0) return [];
  return keepProvenOrigins && handOver.provenOnThisPc === true ? messageSegments([], handOver.runs) : [{ kind: PASTED, text: handOver.text }];
}
