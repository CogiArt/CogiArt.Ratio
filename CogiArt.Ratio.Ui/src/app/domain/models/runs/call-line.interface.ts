// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CallLineKind } from '../../constants/run.constants';
import { OfficialWarnings } from './official-warnings.interface';
import { SearchSource } from './search-source.interface';

export interface CallLine {
  kind: CallLineKind;
  app: string;
  afterMessage: number;
  sources?: SearchSource[] | null;
  warnings?: OfficialWarnings | null;
}
