// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Where the bar's hand-over reads whether a proven received text keeps its origins; without an override it is the shipped constant.
 */
import { InjectionToken } from '@angular/core';
import { KEEP_PROVEN_HAND_OVER_ORIGINS } from '../../domain/constants/bar-page.constants';

export const HAND_OVER_KEEPS_PROVEN_ORIGINS = new InjectionToken<boolean>('HAND_OVER_KEEPS_PROVEN_ORIGINS', {
  providedIn: 'root',
  factory: () => KEEP_PROVEN_HAND_OVER_ORIGINS,
});
