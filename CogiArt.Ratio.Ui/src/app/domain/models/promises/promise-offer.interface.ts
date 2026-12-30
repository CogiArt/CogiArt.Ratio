// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface PromiseOffer {
  readonly promiseId: string;
  readonly matter: string;
  readonly dueOn: string | null;
  readonly saidUtc: string;
  readonly quote: string | null;
}
