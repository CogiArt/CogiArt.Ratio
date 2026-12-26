// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ToastKind } from './toast-kind.type';

export interface Toast {
  readonly id: number;
  readonly text: string;
  readonly kind: ToastKind;
}
