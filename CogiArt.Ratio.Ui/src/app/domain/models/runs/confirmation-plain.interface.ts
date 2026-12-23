// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ConfirmationTemplate } from '../../constants/confirm.constants';

export interface ConfirmationPlain {
  template: ConfirmationTemplate;
  text: string;
  form: string | null;
  orderId: string | null;
}
