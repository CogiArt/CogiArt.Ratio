// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The class the bar page sets on the html element while it lives, so the global style makes the page background transparent, and
 * the texts and commands of the states in which the bar inside the client shell cannot take a request. For the hand-over between the
 * apps (shell contract 2): the ring the role icon steps through, the longest message the bar takes over (the API's default
 * MaxMessageChars) and the hint shown after a text came from another app. KEEP_PROVEN_HAND_OVER_ORIGINS is the one switch of an open
 * owner question (contract 2): false, a received text is always one pasted block; true, a hand-over proven on this PC keeps its Typed
 * and Dictated runs as the owner's speech.
 */
import { KcBarRole, KcBarRoleName } from '@cogiart/common/bar';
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
export const BAR_ROLE_RING: readonly KcBarRoleName[] = [KcBarRole.LISTEN, KcBarRole.WRITE, KcBarRole.CONDUCT];
export const HAND_OVER_MAX_MESSAGE_CHARS = 4000;
export const HAND_OVER_RECEIVED_KEY = 'ratio.bar.received';
export const KEEP_PROVEN_HAND_OVER_ORIGINS = false;
export const BAR_SIGN_IN_STATES: readonly BarAccess[] = [BarAccessState.SIGNED_OUT, BarAccessState.SETUP_REQUIRED];
export const BAR_ACCESS_TEXT_KEYS: Readonly<Record<Exclude<BarAccess, 'ready'>, string>> = {
  [BarAccessState.LOADING]: 'ratio.bar.loading',
  [BarAccessState.SIGNED_OUT]: 'ratio.bar.sign-in-needed',
  [BarAccessState.SETUP_REQUIRED]: 'ratio.bar.setup-needed',
  [BarAccessState.UNREACHABLE]: 'ratio.bar.unreachable',
};
