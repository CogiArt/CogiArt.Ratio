// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The settings sections a hint or a security notice opens, with the id of each section's heading (of the card itself for the
 * connection to another app).
 */
export type SettingsSection = 'ai' | 'app-link' | 'mcp-client' | 'speech';
export const SETTINGS_SECTION_AI = 'ai' as const;
export const SETTINGS_SECTION_APP_LINK = 'app-link' as const;
export const SETTINGS_SECTION_MCP_CLIENT = 'mcp-client' as const;
export const SETTINGS_SECTION_SPEECH = 'speech' as const;
export const SETTINGS_SECTION_HEADING_IDS: Readonly<Record<SettingsSection, string>> = {
  ai: 'ratio-settings-ai-heading',
  'app-link': 'ratio-settings-app-link',
  'mcp-client': 'ratio-settings-mcp-client-heading',
  speech: 'ratio-settings-speech-heading',
};

/** The sections of the profile page the house can lead to. */
export const PROFILE_PREFERENCES_SECTION_ID = 'ratio-profile-preferences-row';
export const PROFILE_SECURITY_SECTION_ID = 'ratio-profile-security-heading';
