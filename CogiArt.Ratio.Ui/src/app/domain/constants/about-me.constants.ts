// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The page that hands the pre-fill for «About me» to the frame, and the name the chat window asks the frame for it by. */
export const ABOUT_ME_PAGE = 'about-me';
export const CONVERSATION_ID_PARAMETER = 'conversationId';
export const ABOUT_ME_ROUTE = `conversations/:${CONVERSATION_ID_PARAMETER}/${ABOUT_ME_PAGE}`;
/** How long a click on the button counts, and how long the page waits for the window of the click to answer. */
export const ABOUT_ME_CLICK_VALID_MS = 60_000;
export const ABOUT_ME_CLICK_ANSWER_MS = 1_000;
