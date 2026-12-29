// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OpenItemEnd, OpenItemKind, OpenItemSource } from '../../constants/open-items.constants';

export interface OpenItem {
  readonly id: string;
  readonly source: OpenItemSource;
  readonly kind: OpenItemKind | null;
  readonly title: string | null;
  readonly detail: string | null;
  readonly createdUtc: string;
  readonly dueOn: string | null;
  readonly link: string | null;
  readonly end: OpenItemEnd | null;
  readonly endedUtc: string | null;
}
