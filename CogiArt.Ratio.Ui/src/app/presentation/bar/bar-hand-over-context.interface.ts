// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Signal } from '@angular/core';
import { BarAccess } from '../../domain/models/bar/bar-access.type';
import { RequestComposerComponent } from '../shared/request-composer/request-composer.component';

export interface BarHandOverContext {
  readonly composer: Signal<RequestComposerComponent>;
  readonly busy: Signal<boolean>;
  readonly errorKey: Signal<string | null>;
  readonly access: Signal<BarAccess>;
}
