// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The values of Regista's run API as the UI uses them: run status, stop reasons, notice kinds, call notice kinds, message roles and the owner's two
 * decisions (with the i18n key of the one-line trace each leaves in the conversation), the routes, the poll interval while a run works
 * in the background, the i18n keys each value is shown with, the settings section each connection notice leads to, and how close to
 * the end the conversation must be scrolled to follow new messages, the kinds of a message segment and the input types that count as typed.
 */
import { SETTINGS_SECTION_AI, SETTINGS_SECTION_MCP_CLIENT, SettingsSection } from '../regista.constants';

export type RunStatus = 'Working' | 'AwaitingConfirmation' | 'Answered' | 'Stopped';
export type RunStopReason = 'None' | 'NoModel' | 'ModelFailed' | 'RoundLimit' | 'TimeBudget' | 'TokenBudget' | 'RunExpired' | 'Cancelled';
export type ConnectionNoticeKind = 'NotConnected' | 'Disabled' | 'NeedsAttention' | 'ToolsAwaitReview' | 'NoUsableTools' | 'NoModel';
export type CallNoticeKind = 'OutcomeUnknown' | 'NewConfirmationNeeded' | 'Refused' | 'RepeatedWriteRefused';
export type RunMessageRole = 'Owner' | 'Assistant';
export type ConfirmationDecision = 'Approve' | 'Decline';

export const APPROVE: ConfirmationDecision = 'Approve';
export const DECLINE: ConfirmationDecision = 'Decline';
export const OWNER_ROLE: RunMessageRole = 'Owner';
export const STOPPED: RunStatus = 'Stopped';
export const WORKING: RunStatus = 'Working';
export const AWAITING_CONFIRMATION: RunStatus = 'AwaitingConfirmation';
export const OUTCOME_UNKNOWN: CallNoticeKind = 'OutcomeUnknown';
export type RequestSegmentKind = 'Speech' | 'Pasted';
export type MessageSegmentKind = RequestSegmentKind | 'Unclassified';
export const SPEECH: RequestSegmentKind = 'Speech';
export const PASTED: RequestSegmentKind = 'Pasted';
export const SEGMENT_REMOVE_PASTED_KEY = 'regista.chat.segment-remove-pasted';
export const SEGMENT_REMOVE_SPEECH_KEY = 'regista.chat.segment-remove-speech';
export const TYPED_INPUT_TYPES: ReadonlySet<string> = new Set([
  'insertText',
  'insertCompositionText',
  'insertFromComposition',
  'insertLineBreak',
  'insertParagraph',
]);
export const TYPED_DELETE_PREFIX = 'delete';
export const INSERT_TEXT_INPUT_TYPE = 'insertText';
export const LINE_BREAK_INPUT_TYPES: ReadonlySet<string> = new Set(['insertLineBreak', 'insertParagraph']);
export const COMPOSITION_INPUT_TYPES: ReadonlySet<string> = new Set(['insertCompositionText', 'insertFromComposition']);
export const COMPOSITION_EVENT_INPUT_TYPES: ReadonlySet<string> = new Set([
  'insertCompositionText',
  'insertFromComposition',
  'deleteCompositionText',
  'deleteByComposition',
]);
export const LINE_BREAK = '\n';
export const TEXT_PLAIN = 'text/plain';
export const RUNS_PATH = '/api/runs';
export const CONFIRMATIONS_SEGMENT = 'confirmations';
export const CANCEL_SEGMENT = 'cancel';
export const AFTER_PARAM = 'after';
export const POLL_INTERVAL_MS = 1000;
export const POLL_RETRIES = 3;
export const EXPIRY_TIME_FORMAT = 'HH:mm';

export const STOP_REASON_KEYS: Readonly<Record<RunStopReason, string | null>> = {
  None: null,
  NoModel: 'regista.stop.no-model',
  ModelFailed: 'regista.stop.model-failed',
  RoundLimit: 'regista.stop.round-limit',
  TimeBudget: 'regista.stop.time-budget',
  TokenBudget: 'regista.stop.token-budget',
  RunExpired: 'regista.stop.run-expired',
  Cancelled: 'regista.stop.cancelled',
};

export const NOTICE_KEYS: Readonly<Record<ConnectionNoticeKind, string>> = {
  NotConnected: 'regista.notice.not-connected',
  Disabled: 'regista.notice.disabled',
  NeedsAttention: 'regista.notice.needs-attention',
  ToolsAwaitReview: 'regista.notice.tools-await-review',
  NoUsableTools: 'regista.notice.no-usable-tools',
  NoModel: 'regista.notice.no-model',
};

export const NOTICE_SECTIONS: Readonly<Record<ConnectionNoticeKind, SettingsSection>> = {
  NotConnected: SETTINGS_SECTION_MCP_CLIENT,
  Disabled: SETTINGS_SECTION_MCP_CLIENT,
  NeedsAttention: SETTINGS_SECTION_MCP_CLIENT,
  ToolsAwaitReview: SETTINGS_SECTION_MCP_CLIENT,
  NoUsableTools: SETTINGS_SECTION_MCP_CLIENT,
  NoModel: SETTINGS_SECTION_AI,
};

export const NOTICE_LINK_KEYS: Readonly<Record<SettingsSection, string>> = {
  ai: 'regista.notice.open-ai',
  'mcp-client': 'regista.notice.open-mcp-client',
};

export const WORKING_KEY = 'regista.chat.working';
export const WORKING_CONFIRMED_KEY = 'regista.chat.working-confirmed';
export const FOLLOW_END_THRESHOLD_PX = 48;

export const CALL_NOTICE_KEYS: Readonly<Record<CallNoticeKind, string>> = {
  OutcomeUnknown: 'regista.call.outcome-unknown',
  NewConfirmationNeeded: 'regista.call.new-confirmation-needed',
  Refused: 'regista.call.refused',
  RepeatedWriteRefused: 'regista.call.repeated-write-refused',
};

export const DECISION_TRACE_KEYS: Readonly<Record<ConfirmationDecision, string>> = {
  Approve: 'regista.decided.approved',
  Decline: 'regista.decided.declined',
};

export const ERROR_BUSY_KEY = 'regista.error.busy';
export const ERROR_MESSAGE_INVALID_KEY = 'regista.error.message-invalid';
export const ERROR_NOT_FOUND_KEY = 'regista.error.not-found';
export const ERROR_FAILED_KEY = 'regista.error.failed';
export const HTTP_BAD_REQUEST = 400;
export const HTTP_NOT_FOUND = 404;
export const HTTP_CONFLICT = 409;
