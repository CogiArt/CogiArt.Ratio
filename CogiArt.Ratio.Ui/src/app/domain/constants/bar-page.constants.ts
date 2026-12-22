// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The class the bar page sets on the html element while it lives, so the global style makes the page background transparent, and
 * the texts and commands of the states in which the bar inside the client shell cannot take a request.
 */
import { BarAccess } from '../models/bar/bar-access.type';

export const BAR_PAGE_CLASS = 'ratio-bar-page';

export const BarAccessState = {
  READY: 'ready',
  LOADING: 'loading',
  SIGNED_OUT: 'signed-out',
  SETUP_REQUIRED: 'setup-required',
  UNREACHABLE: 'unreachable',
} as const satisfies Readonly<Record<string, BarAccess>>;
export const PAGE_VISIBLE: DocumentVisibilityState = 'visible';
export const BAR_SIGN_IN_STATES: readonly BarAccess[] = [BarAccessState.SIGNED_OUT, BarAccessState.SETUP_REQUIRED];
export const BAR_ACCESS_TEXT_KEYS: Readonly<Record<Exclude<BarAccess, 'ready'>, string>> = {
  [BarAccessState.LOADING]: 'ratio.bar.loading',
  [BarAccessState.SIGNED_OUT]: 'ratio.bar.sign-in-needed',
  [BarAccessState.SETUP_REQUIRED]: 'ratio.bar.setup-needed',
  [BarAccessState.UNREACHABLE]: 'ratio.bar.unreachable',
};
