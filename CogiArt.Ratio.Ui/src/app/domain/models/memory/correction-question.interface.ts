// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DraftTemplateKind } from '../../constants/correction.constants';

export interface CorrectionQuestion {
  words: string;
  template: DraftTemplateKind | null;
}
