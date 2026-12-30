// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The spoken conversation («Gespräch») as Ratio shows it: the version and the device-local name of the notice read before the first
 * start, how often the mode is announced to the other windows, how long another window's voice counts without saying it ended, and
 * the i18n keys of its button, state words, notice and marks.
 * @param CONVERSATION_NOTICE_VERSION - Raise it when the text of the notice changes in content, so it is shown again
 * @param CONVERSATION_PRESENCE_INTERVAL_MS - Half of what another window waits for a recording it never heard end
 */
import { ConversationState, ConversationStates } from '@cogiart/common/speech';
import { OTHER_RECORDING_TIMEOUT_MS } from './voice.constants';

export const CONVERSATION_NOTICE_VERSION = 1;
export const CONVERSATION_NOTICE_STORAGE_NAME = 'conversation-notice';
export const CONVERSATION_PRESENCE_INTERVAL_MS = OTHER_RECORDING_TIMEOUT_MS / 2;
export const OTHER_SPEAKING_TIMEOUT_MS = 300_000;

export const CONVERSATION_BUTTON_KEY = 'ratio.conversation.button';
export const CONVERSATION_STATE_KEYS: Readonly<Record<Exclude<ConversationState, typeof ConversationStates.OFF>, string>> = {
  [ConversationStates.LISTENING]: 'ratio.conversation.state.listening',
  [ConversationStates.UNDERSTANDING]: 'ratio.conversation.state.understanding',
  [ConversationStates.THINKING]: 'ratio.conversation.state.thinking',
  [ConversationStates.SPEAKING]: 'ratio.conversation.state.speaking',
  [ConversationStates.AWAITING_CLICK]: 'ratio.conversation.state.awaiting-click',
};
