// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DraftNoteKind } from '../../constants/run.constants';

export interface DraftNote {
  kind: DraftNoteKind;
  url: string | null;
}
