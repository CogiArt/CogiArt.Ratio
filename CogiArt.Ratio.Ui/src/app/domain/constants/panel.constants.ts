// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The chat panel /panel and its channel to the input bar /bar.
 * @param PANEL_PAGE_CLASS - Class on the html element while the panel page lives, so the global style keeps the page background transparent
 * @param RUN_ID_PATTERN - The shape of a run id; anything else from the address or the channel is ignored
 * @param CONVERSATION_CHANNEL - Name of the same-origin broadcast channel; it carries event names, run ids and random recorder ids, never text
 * @param PANEL_CANCEL_ACTION, PANEL_BACK_ACTION - Keys of the app's commands in the head of the panel, also the names of their symbols
 */
export const PANEL_PAGE_CLASS = 'ratio-panel-page';
export const RUN_ID_PATTERN = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
export const CONVERSATION_CHANNEL = 'ratio-conversation';
export const RUN_ACCEPTED_MESSAGE = 'run-accepted';
export const CONVERSATION_CLEARED_MESSAGE = 'conversation-cleared';
export const PANEL_CLOSED_MESSAGE = 'panel-closed';
export const CARD_WAITING_MESSAGE = 'card-waiting';
export const SIGNED_OUT_MESSAGE = 'signed-out';
export const SIGNED_IN_MESSAGE = 'signed-in';
export const CARD_SETTLED_MESSAGE = 'card-settled';
export const SPEAKING_MESSAGE = 'speaking';
export const RECORDING_STARTED_MESSAGE = 'recording-started';
export const RECORDING_ENDED_MESSAGE = 'recording-ended';
export const RUN_ACTIVITY_MESSAGE = 'run-activity';
export const PANEL_EMPTY_KEY = 'ratio.panel.empty';
export const PANEL_EXPIRED_KEY = 'ratio.panel.expired';
export const PANEL_CANCEL_ACTION = 'cancel';
export const PANEL_CANCEL_KEY = 'ratio.panel.cancel';
export const PANEL_BACK_ACTION = 'back';
export const PANEL_BACK_KEY = 'ratio.panel.back-to-current';
