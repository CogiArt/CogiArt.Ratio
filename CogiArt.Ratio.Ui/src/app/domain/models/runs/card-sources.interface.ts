// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ForeignSource } from './foreign-source.interface';

export interface CardSources {
  connections: ForeignSource[];
  pastedText: boolean;
  rememberedPastedText?: boolean;
}
