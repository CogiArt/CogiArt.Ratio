// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Rule 6 mapping: the origin the shared bar gives a run of the owner's text decides the kind of the segment Ratio sends. Only Typed and
 * Dictated (the owner's own speech) become Speech; Heard (sent by the conversation mode, seen by nobody) has a kind of its own;
 * Foreign, and anything this table does not know, becomes Pasted.
 * @param origin - The origin of a run of the bar's field as a string; an unknown or missing value counts as Pasted
 */
import { KcBarOrigin } from '@cogiart/common/bar';
import { HEARD_SEGMENT_KIND } from '../constants/heard.constants';
import { PASTED, RequestSegmentKind, SPEECH } from '../constants/run.constants';

export const SEGMENT_KIND_OF_ORIGIN: Readonly<Record<KcBarOrigin, RequestSegmentKind>> = {
  Typed: SPEECH,
  Dictated: SPEECH,
  Heard: HEARD_SEGMENT_KIND,
  Foreign: PASTED,
};

export function segmentKindOfOrigin(origin: string): RequestSegmentKind {
  return Object.hasOwn(SEGMENT_KIND_OF_ORIGIN, origin) ? SEGMENT_KIND_OF_ORIGIN[origin as KcBarOrigin] : PASTED;
}
