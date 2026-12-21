// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The settings sections a hint on the main page opens, with the id of each section's heading.
 */
export type SettingsSection = 'ai' | 'mcp-client' | 'speech';
export const SETTINGS_SECTION_AI = 'ai' as const;
export const SETTINGS_SECTION_MCP_CLIENT = 'mcp-client' as const;
export const SETTINGS_SECTION_SPEECH = 'speech' as const;
export const SETTINGS_SECTION_HEADING_IDS: Readonly<Record<SettingsSection, string>> = {
  ai: 'ratio-settings-ai-heading',
  'mcp-client': 'ratio-settings-mcp-client-heading',
  speech: 'ratio-settings-speech-heading',
};
