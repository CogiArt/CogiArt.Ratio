// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The sections of Ratio's own settings and profile as the frame names them to the house (one settings page for all apps): each one
 * is a page of Ratio and the element it scrolls to. Without a house nothing of this shows. The ids must differ from the page ids.
 */
import { PROFILE_URL, SETTINGS_URL } from '../../../domain/constants/app-paths.constants';
import {
  PROFILE_PREFERENCES_SECTION_ID,
  PROFILE_SECURITY_SECTION_ID,
  SETTINGS_SECTION_HEADING_IDS,
} from '../../../domain/constants/settings-sections.constants';

export const FRAME_SETTINGS_SECTIONS = [
  { id: 'connections', labelKey: 'ratio.settings.section.mcp-client', path: SETTINGS_URL, fragment: SETTINGS_SECTION_HEADING_IDS['mcp-client'] },
  { id: 'ai', labelKey: 'ratio.settings.section.ai', path: SETTINGS_URL, fragment: SETTINGS_SECTION_HEADING_IDS.ai },
  { id: 'speech', labelKey: 'ratio.settings.section.speech', path: SETTINGS_URL, fragment: SETTINGS_SECTION_HEADING_IDS.speech },
  { id: 'preferences', labelKey: 'ratio.profile.preferences', path: PROFILE_URL, fragment: PROFILE_PREFERENCES_SECTION_ID },
  { id: 'security', labelKey: 'ratio.profile.section.security', path: PROFILE_URL, fragment: PROFILE_SECURITY_SECTION_ID },
] as const;
