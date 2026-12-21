// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faBookOpen, faComments, faGear } from '@fortawesome/free-solid-svg-icons';
import { AppPaths } from '../../../domain/constants/app-paths.constants';
import { NavItem } from './nav-item.interface';

export const NAV_ITEMS: readonly NavItem[] = [
  { id: 'main', path: AppPaths.RATIO, labelKey: 'ratio.nav.main', icon: faComments },
  { id: 'memory', path: AppPaths.MEMORY, labelKey: 'ratio.nav.memory', icon: faBookOpen },
];

export const NAV_BOTTOM_ITEMS: readonly NavItem[] = [{ id: 'settings', path: AppPaths.SETTINGS, labelKey: 'ratio.nav.settings', icon: faGear }];
