// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcIconBookOpenComponent, KcIconChatComponent } from '@cogiart/common/frame';
import { MEMORY_URL, RATIO_URL } from '../../../domain/constants/app-paths.constants';
import { ShellPage } from './shell-page.interface';

export const MAIN_PAGE_ID = 'main';
export const MEMORY_PAGE_ID = 'memory';
/** The name of the conversations' place while it leads back to the one left open. */
export const BACK_TO_CONVERSATION_KEY = 'ratio.nav.back-to-conversation';

export const SHELL_PAGES: readonly ShellPage[] = [
  { id: MAIN_PAGE_ID, path: RATIO_URL, labelKey: 'ratio.nav.main', icon: KcIconChatComponent, symbol: 'chat' },
  { id: MEMORY_PAGE_ID, path: MEMORY_URL, labelKey: 'ratio.nav.memory', icon: KcIconBookOpenComponent, symbol: 'book-open' },
];

export const SHELL_SOURCE_LINK_ID = 'source-code';
export const SHELL_SOURCE_LABEL_KEY = 'ratio.footer.source-code';
export const SHELL_APP_NAME_KEY = 'ratio.app.name';
