// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The routes of Ratio and the URLs built from them.
 * @param AppPaths - Path segments: the two auth pages, the page a browser comes back to from the house, the confirmation in its own window, the overview (the start after sign-in), the main page "Ratio", the bar page (the Ratio bar alone), the chat panel, the memory page, the profile and the settings
 * @param RETURN_URL_PARAMETER - Query parameter of the sign-in page that carries the page the owner wanted
 * @param SETTINGS_SECTION_PARAMETER - Query parameter of the settings page that names the section to bring into view
 */
export const AppPaths = {
  LOGIN: 'login',
  SETUP: 'setup',
  FROM_HOUSE: 'from-house',
  CONFIRM: 'modal/confirm',
  OVERVIEW: 'overview',
  RATIO: 'ratio',
  BAR: 'bar',
  PANEL: 'panel',
  MEMORY: 'memory',
  PROFILE: 'profile',
  SETTINGS: 'settings',
} as const;

export const ROOT_URL = '/';
export const LOGIN_URL = `/${AppPaths.LOGIN}`;
export const SETUP_URL = `/${AppPaths.SETUP}`;
export const FROM_HOUSE_URL = `/${AppPaths.FROM_HOUSE}`;
export const CONFIRM_URL = `/${AppPaths.CONFIRM}`;
export const BAR_URL = `/${AppPaths.BAR}`;
export const PANEL_URL = `/${AppPaths.PANEL}`;
export const OVERVIEW_URL = `/${AppPaths.OVERVIEW}`;
export const RATIO_URL = `/${AppPaths.RATIO}`;
export const MEMORY_URL = `/${AppPaths.MEMORY}`;
export const PROFILE_URL = `/${AppPaths.PROFILE}`;
export const SETTINGS_URL = `/${AppPaths.SETTINGS}`;
export const DEFAULT_SIGNED_IN_URL = OVERVIEW_URL;
export const RETURN_URL_PARAMETER = 'returnUrl';
export const SETTINGS_SECTION_PARAMETER = 'section';
