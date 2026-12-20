// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Regista's own settings for the web UI: the request guard header its API requires on every write, the prefix of its browser storage
 * keys, its name for the library texts that name the app, the three pages of the shell and the settings sections a hint on the main page
 * opens (with the id of each section's heading).
 */
export const REQUEST_GUARD_HEADER = 'X-Regista-Request';
export const REQUEST_GUARD_HEADER_VALUE = '1';
export const API_PATH_PREFIX = '/api/';
export const REGISTA_STORAGE_PREFIX = 'regista.';
export const REGISTA_APP_NAME = 'Regista';
export const REGISTA_FALLBACK_LANGUAGE = 'de';

export type RegistaPage = 'main' | 'memory' | 'settings';
export const MAIN_PAGE: RegistaPage = 'main';
export const MEMORY_PAGE: RegistaPage = 'memory';
export const SETTINGS_PAGE: RegistaPage = 'settings';

export type SettingsSection = 'ai' | 'mcp-client' | 'speech';
export const SETTINGS_SECTION_AI = 'ai' as const;
export const SETTINGS_SECTION_MCP_CLIENT = 'mcp-client' as const;
export const SETTINGS_SECTION_SPEECH = 'speech' as const;
export const SETTINGS_SECTION_HEADING_IDS: Readonly<Record<SettingsSection, string>> = {
  ai: 'regista-settings-ai-heading',
  'mcp-client': 'regista-settings-mcp-client-heading',
  speech: 'regista-settings-speech-heading',
};
