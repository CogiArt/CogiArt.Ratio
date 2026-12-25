// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Where a security notice of the library leads in Ratio: the card "Settings from another app" of the settings page, which
 * disconnects. Ratio connects no apps to its own sign-in, so it names no other place.
 */
import { KcOwnerNoticePlaces } from '@cogiart/common/auth';
import { SETTINGS_SECTION_PARAMETER, SETTINGS_URL } from './app-paths.constants';
import { SETTINGS_SECTION_APP_LINK } from './settings-sections.constants';

export const OWNER_NOTICE_PLACES: KcOwnerNoticePlaces = {
  linkSource: { path: SETTINGS_URL, queryParams: { [SETTINGS_SECTION_PARAMETER]: SETTINGS_SECTION_APP_LINK } },
};
