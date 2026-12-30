// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CorrectionAnswerKind } from '../../constants/correction.constants';
import { RequestSegmentKind } from '../../constants/run.constants';

export interface CorrectionAnswer {
  answer: CorrectionAnswerKind;
  text?: string;
  itemId?: string;
  textKind?: RequestSegmentKind;
}
