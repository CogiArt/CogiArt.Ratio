// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns the section name of a route's query parameter into a settings section; a missing or unknown name is no section.
 * @param value - The query parameter as the router delivers it
 */
import { SETTINGS_SECTION_HEADING_IDS, SettingsSection } from '../constants/settings-sections.constants';

export function toSettingsSection(value: string | null | undefined): SettingsSection | null {
  return value !== null && value !== undefined && Object.hasOwn(SETTINGS_SECTION_HEADING_IDS, value) ? (value as SettingsSection) : null;
}
