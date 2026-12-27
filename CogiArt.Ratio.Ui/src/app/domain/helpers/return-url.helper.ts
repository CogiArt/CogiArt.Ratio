// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Accepts a return URL after sign-in only when it is a path inside the app; anything else (missing, protocol-relative, absolute, with a
 * backslash or a control character, undecodable, or the sign-in, setup, return and confirmation pages themselves) leads to the main page. The value is checked
 * as given and once more after one round of percent-decoding, so an encoded "//" or "\" does not slip through.
 * The one exception among these pages is the way back to a confirmation exactly as the library names it (kcConfirmIsReturnAddress).
 * @param raw - The returnUrl query parameter
 */
import { kcConfirmIsReturnAddress } from '@cogiart/common/confirm';
import { CONFIRM_URL, DEFAULT_SIGNED_IN_URL, FROM_HOUSE_URL, LOGIN_URL, ROOT_URL, SETUP_URL } from '../constants/app-paths.constants';

const PATH_END = /[?#;]/;
const TRAILING_SLASHES = /\/+$/;
const SECOND_CHARACTER_UNSAFE = /^\/(?:[/\\]|%2f|%5c)/i;
const BACKSLASH = '\\';
const FIRST_PRINTABLE_CODE = 0x20;
const DELETE_CODE = 0x7f;

const hasControlCharacterOrBackslash = (value: string): boolean =>
  [...value].some((character) => {
    const code = character.charCodeAt(0);
    return character === BACKSLASH || code < FIRST_PRINTABLE_CODE || code === DELETE_CODE;
  });

const decodeOnce = (value: string): string | null => {
  try {
    return decodeURIComponent(value);
  } catch {
    return null;
  }
};

const isSafeInAppPath = (value: string): boolean =>
  value.startsWith(ROOT_URL) && !SECOND_CHARACTER_UNSAFE.test(value) && !hasControlCharacterOrBackslash(value);

const pathOf = (url: string): string => url.split(PATH_END)[0].replace(TRAILING_SLASHES, '').toLowerCase();

export function isUrlOfPage(url: string, pageUrl: string): boolean {
  return pathOf(url) === pageUrl;
}

export function isSetupPageUrl(url: string): boolean {
  return pathOf(url) === SETUP_URL;
}

export function isReturnPageUrl(url: string): boolean {
  return pathOf(url) === FROM_HOUSE_URL;
}

export function isConfirmPageUrl(url: string): boolean {
  return pathOf(url) === CONFIRM_URL;
}

export function isAuthPageUrl(url: string): boolean {
  return pathOf(url) === LOGIN_URL || isSetupPageUrl(url) || isReturnPageUrl(url) || isConfirmPageUrl(url);
}

export function safeReturnUrl(raw: string | null | undefined): string {
  if (!raw) return DEFAULT_SIGNED_IN_URL;
  const decoded = decodeOnce(raw);
  if (decoded === null || !isSafeInAppPath(raw) || !isSafeInAppPath(decoded)) return DEFAULT_SIGNED_IN_URL;
  if (isAuthPageUrl(raw) || isAuthPageUrl(decoded)) return kcConfirmIsReturnAddress(raw) ? raw : DEFAULT_SIGNED_IN_URL;
  return raw;
}
