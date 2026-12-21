// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Ratio's own settings for the web UI: the request guard header its API requires on every write, the prefix of its browser storage
 * keys, its name for the library texts that name the app, the three pages of the shell and the settings sections a hint on the main page
 * opens (with the id of each section's heading).
 */
export const REQUEST_GUARD_HEADER = 'X-Ratio-Request';
export const REQUEST_GUARD_HEADER_VALUE = '1';
export const API_PATH_PREFIX = '/api/';
export const RATIO_STORAGE_PREFIX = 'regista.';
export const RATIO_APP_NAME = 'Ratio';
export const RATIO_FALLBACK_LANGUAGE = 'de';

export type RatioPage = 'main' | 'memory' | 'settings';
export const MAIN_PAGE: RatioPage = 'main';
export const MEMORY_PAGE: RatioPage = 'memory';
export const SETTINGS_PAGE: RatioPage = 'settings';

export type SettingsSection = 'ai' | 'mcp-client' | 'speech';
export const SETTINGS_SECTION_AI = 'ai' as const;
export const SETTINGS_SECTION_MCP_CLIENT = 'mcp-client' as const;
export const SETTINGS_SECTION_SPEECH = 'speech' as const;
export const SETTINGS_SECTION_HEADING_IDS: Readonly<Record<SettingsSection, string>> = {
  ai: 'ratio-settings-ai-heading',
  'mcp-client': 'ratio-settings-mcp-client-heading',
  speech: 'ratio-settings-speech-heading',
};
