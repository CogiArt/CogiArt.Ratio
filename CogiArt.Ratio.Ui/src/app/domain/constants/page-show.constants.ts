// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Fixed values of showing a page on request.
 * @param PAGE_SHOW_OWN_ROLE - Ratio's own role in the library's list
 * @param PAGE_SHOW_CHAT_PAGE - The name the chat window of a web frame passes, with "role/page" as its id
 * @param PAGE_SHOW_SECTIONS - The pages an older client can open in another app
 */
export const PAGE_SHOW_OWN_ROLE = 'conduct';
export const PAGE_SHOW_CHAT_PAGE = 'shown';
/** The same for a move nobody clicked: the main window is not opened for it. */
export const PAGE_SHOW_CHAT_ITSELF_PAGE = 'shown-itself';
export const PAGE_SHOW_SECTIONS: readonly string[] = ['settings', 'profile'];
export const PAGE_SHOW_WINDOW_PATHS: readonly string[] = ['/bar', '/panel'];
export const PAGE_SHOW_KEYS = { failed: 'ratio.guide.failed',
  stayed: 'ratio.guide.stayed',
  unsaved: 'ratio.guide.unsaved', conversationEnded: 'ratio.guide.conversation-ended' } as const;
