// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reserved same-origin paths through which a page hosted in the client shell talks to it without any IPC: the page navigates there,
 * the shell cancels the navigation and acts. They must stay equal to the paths the shell mirrors. They are sent only when hosted,
 * because in a plain browser the navigation would really happen.
 * - BAR_READY_URL: the bar page has started (BAR_CONTRACT_PARAMETER: the version of these bar signals)
 * - BAR_CLOSE_URL, BAR_ESCAPE_URL: fold the bar away; Escape in the bar
 * - BAR_SENT_URL with BAR_ORDER_PARAMETER: a run was accepted
 * - BAR_LOGIN_URL, BAR_SETTINGS_URL: open the sign-in or the settings page in the shell's text window
 * - BAR_TOGGLE_ANSWER_URL: show or hide the answer
 * - BAR_DRAG_URL: the primary button went down on the grip
 * - PANEL_CLOSE_URL: hide the chat panel (the only signal the panel window may send)
 * - SHELL_MIC_RESET_URL: forget the stored microphone permission of the window
 * - SHELL_MIC_PRIVACY_URL: open the microphone privacy settings of the operating system
 */
export const BAR_READY_URL = '/bar/__ready';
export const BAR_CLOSE_URL = '/bar/__close';
export const BAR_ESCAPE_URL = '/bar/__escape';
export const BAR_SENT_URL = '/bar/__sent';
export const BAR_LOGIN_URL = '/bar/__login';
export const BAR_TOGGLE_ANSWER_URL = '/bar/__toggle-answer';
export const BAR_SETTINGS_URL = '/bar/__settings';
export const BAR_DRAG_URL = '/bar/__drag';
export const PANEL_CLOSE_URL = '/panel/__close';
export const SHELL_MIC_RESET_URL = '/__shell/mic-reset';
export const SHELL_MIC_PRIVACY_URL = '/__shell/mic-privacy';
export const BAR_CONTRACT_PARAMETER = 'contract';
export const BAR_SIGNAL_CONTRACT = 1;
export const BAR_ORDER_PARAMETER = 'orderId';
