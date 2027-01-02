// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The chat panel /panel and its channel to the input bar /bar.
 * @param PANEL_PAGE_CLASS - Class on the html element while the panel page lives, so the global style keeps the page background transparent
 * @param RUN_ID_PATTERN - The shape of a run id; anything else from the address or the channel is ignored
 * @param CONVERSATION_CHANNEL - Name of the same-origin broadcast channel; it carries event names, run and conversation ids and random recorder ids, never text
 */
export const PANEL_PAGE_CLASS = 'ratio-panel-page';
export const RUN_ID_PATTERN = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
export const CONVERSATION_CHANNEL = 'ratio-conversation';
export const RUN_ACCEPTED_MESSAGE = 'run-accepted';
export const PAGE_WISHED_MESSAGE = 'page-wished';
export const CONVERSATION_CLEARED_MESSAGE = 'conversation-cleared';
export const PANEL_CLOSED_MESSAGE = 'panel-closed';
export const CARD_WAITING_MESSAGE = 'card-waiting';
export const SIGNED_OUT_MESSAGE = 'signed-out';
export const SIGNED_IN_MESSAGE = 'signed-in';
export const CARD_SETTLED_MESSAGE = 'card-settled';
export const SPEAKING_MESSAGE = 'speaking';
export const SPEAKING_ENDED_MESSAGE = 'speaking-ended';
export const RECORDING_STARTED_MESSAGE = 'recording-started';
export const RECORDING_ENDED_MESSAGE = 'recording-ended';
export const WARNING_UNHEARD_MESSAGE = 'warning-unheard';
export const WARNING_ASKED_MESSAGE = 'warning-asked';
export const WARNING_PLAYED_MESSAGE = 'warning-played';
export const ABOUT_ME_ASKED_MESSAGE = 'about-me-asked';
export const ABOUT_ME_CLICKED_MESSAGE = 'about-me-clicked';
export const RUN_ACTIVITY_MESSAGE = 'run-activity';
export const PANEL_EMPTY_KEY = 'ratio.panel.empty';
export const PANEL_EXPIRED_KEY = 'ratio.panel.expired';
