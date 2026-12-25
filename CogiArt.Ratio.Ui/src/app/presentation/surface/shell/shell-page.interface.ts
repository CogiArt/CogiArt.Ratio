// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Type } from '@angular/core';

export interface ShellPage {
  readonly id: string;
  readonly path: string;
  readonly labelKey: string;
  readonly icon: Type<unknown>;
  /** The name of the symbol the shared pages show for it. */
  readonly symbol: string;
}
