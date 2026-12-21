// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Toast settings of Ratio: the two kinds of toast, how long each stays, how many show at once, and the session state that empties the stack.
 * @param TOAST_SUCCESS_DISMISS_MS - Milliseconds a confirmation stays
 * @param TOAST_ERROR_DISMISS_MS - Milliseconds an error stays (longer, so it can be read)
 * @param TOAST_STACK_LIMIT - The most toasts shown at once; a new one pushes the oldest out
 */
export const TOAST_SUCCESS = 'success';
export const TOAST_ERROR = 'error';
export const TOAST_SUCCESS_DISMISS_MS = 4000;
export const TOAST_ERROR_DISMISS_MS = 8000;
export const TOAST_STACK_LIMIT = 4;
export const TOAST_SIGNED_OUT_STATE = 'SignedOut';
export const TOAST_CLOSE_KEY = 'common.close';
export const TOAST_ROLE_STATUS = 'status';
export const TOAST_ROLE_ALERT = 'alert';
export const TOAST_LIVE_POLITE = 'polite';
export const TOAST_LIVE_ASSERTIVE = 'assertive';
