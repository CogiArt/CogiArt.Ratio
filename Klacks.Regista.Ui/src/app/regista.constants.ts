// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Regista's own settings for the web UI: the request guard header its API requires on every write, the prefix of its browser storage
 * keys, its name for the library texts that name the app, and the two pages of the shell.
 */
export const REQUEST_GUARD_HEADER = 'X-Regista-Request';
export const REQUEST_GUARD_HEADER_VALUE = '1';
export const API_PATH_PREFIX = '/api/';
export const REGISTA_STORAGE_PREFIX = 'regista.';
export const REGISTA_APP_NAME = 'Regista';
export const REGISTA_FALLBACK_LANGUAGE = 'de';

export type RegistaPage = 'main' | 'settings';
export const MAIN_PAGE: RegistaPage = 'main';
export const SETTINGS_PAGE: RegistaPage = 'settings';
