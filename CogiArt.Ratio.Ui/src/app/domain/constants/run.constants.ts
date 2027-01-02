// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The values of Ratio's run API as the UI uses them: run status, stop reasons, notice kinds, call notice kinds, message roles and the owner's two
 * decisions (with the i18n key of the one-line trace each leaves in the conversation), the routes, the poll intervals while a run works
 * in the background (in the conversation mode a shorter one, and for how long), the i18n keys each value is shown with, the settings section each connection notice leads to, and how close to
 * the end the conversation must be scrolled to follow new messages, the kinds of a message segment, how long the
 * card buttons stay blocked after a card moved, how long after a card ran out its run is read again, and the problem code of a request
 * refused because a card waits.
 */
import { AppPage } from '../models/runs/app-page.interface';
import { HEARD_SEGMENT_KIND } from './heard.constants';
import { SETTINGS_SECTION_AI, SETTINGS_SECTION_MCP_CLIENT, SettingsSection } from './settings-sections.constants';

export type RunStatus = 'Working' | 'AwaitingConfirmation' | 'Answered' | 'Stopped';
export type RunStopReason = 'None' | 'NoModel' | 'ModelFailed' | 'RoundLimit' | 'TimeBudget' | 'TokenBudget' | 'RunExpired' | 'Cancelled' | 'Interrupted' | 'OwnValuesUnknown';
export type ConnectionNoticeKind = 'NotConnected' | 'Disabled' | 'NeedsAttention' | 'ToolsAwaitReview' | 'NoUsableTools' | 'NoModel' | 'NotReachable';
export type CallNoticeKind =
  | 'OutcomeUnknown'
  | 'NewConfirmationNeeded'
  | 'Refused'
  | 'NotReached'
  | 'NotSent'
  | 'RepeatedWriteRefused'
  | 'JobNoModel'
  | 'JobModelFailed'
  | 'JobRoundConflict'
  | 'DoneReadInApp'
  | 'JobNotFound'
  | 'JobOrderReleased'
  | 'JobForeignOrder'
  | 'JobInsertedValues'
  | 'JobEmptyText' | 'SearchUnknown' | 'SearchRepeatRefused';
export type CallLineKind =
  'Looked' | 'NoAnswer' | 'NoAccess' | 'AnswerError' | 'NotAsked' | 'Withheld' | 'StillWorking' | 'NoSuchTool' | 'WriteFailed'
  | 'PartlyWithheld' | 'NotReached' | 'WeatherLooked' | 'NeedsAsk'
  | 'SearchFound' | 'SearchEmpty' | 'SearchDailyLimit' | 'SearchNoKey'
  | 'SearchKeyRefused' | 'SearchServiceLimit' | 'SearchUnavailable' | 'SearchInvalid'
  | 'WarningsFound' | 'WarningsNone' | 'WarningsFailed' | 'WarningsLoading' | 'WarningsNoPlace';
export type RunMessageRole = 'Owner' | 'Assistant';
export type ConfirmationDecision = 'Approve' | 'Decline';

/** The confirmation of a waiting call in Ratio's own window: its kind for the page around, and how its reference starts. */
export const CONFIRM_KIND = 'confirm';
export const CONFIRM_RUN_PREFIX = 'run-';
export const APPROVE: ConfirmationDecision = 'Approve';
export const DECLINE: ConfirmationDecision = 'Decline';
export const OWNER_ROLE: RunMessageRole = 'Owner';
export const ASSISTANT_ROLE: RunMessageRole = 'Assistant';
export const ANSWERED: RunStatus = 'Answered';
export const STOPPED: RunStatus = 'Stopped';
export const WORKING: RunStatus = 'Working';
export const AWAITING_CONFIRMATION: RunStatus = 'AwaitingConfirmation';
export const OUTCOME_UNKNOWN: CallNoticeKind = 'OutcomeUnknown';
export const CALL_NOT_REACHED = 'NotReached' as const;
export const CALL_NO_ANSWER = 'NoAnswer' as const;
export const NOTICE_NOT_REACHABLE = 'NotReachable' as const;
export const NOT_RUN_NOTICES: ReadonlySet<CallNoticeKind> = new Set<CallNoticeKind>(['NotReached', 'NotSent']);
export type RequestSegmentKind = 'Speech' | 'Pasted' | typeof HEARD_SEGMENT_KIND;
export type MessageSegmentKind = RequestSegmentKind | 'Unclassified';
export const SPEECH: RequestSegmentKind = 'Speech';
export const PASTED: RequestSegmentKind = 'Pasted';
export const SEGMENT_REMOVE_PASTED_KEY = 'ratio.chat.segment-remove-pasted';
export const SEGMENT_REMOVE_SPEECH_KEY = 'ratio.chat.segment-remove-speech';
export const SEGMENT_MORE_ROWS_KEY = 'ratio.chat.more-rows';
export const SEND_HELD_KEY = 'ratio.chat.send-held';
export const DICTATION_SEPARATOR = ' ';
export const TRAILING_WHITESPACE = /\s$/;
export const RUNS_PATH = '/api/runs';
export const READINESS_PATH = '/api/readiness';
export const CONFIRMATIONS_SEGMENT = 'confirmations';
export const CANCEL_SEGMENT = 'cancel';
export const AFTER_PARAM = 'after';
export const CURRENT_RUNS_PATH = `${RUNS_PATH}/current`;
export const CLOSE_RUNS_PATH = `${CURRENT_RUNS_PATH}/close`;
export const POLL_INTERVAL_MS = 1000;
export const POLL_TALK_INTERVAL_MS = 300;
export const POLL_TALK_LIMIT_MS = 10_000;
export const READINESS_RECHECK_MS = 10_000;
export const POLL_RETRIES = 3;
export const CARD_HOLD_MS = 700;
export const CARD_EXPIRY_REREAD_DELAY_MS = 1000;
export const CARD_EXPIRY_RECHECK_MS = 15_000;
export const CARD_EXPIRY_RECHECK_WINDOW_MS = 600_000;
export const CONFIRMATION_WAITING_CODE = 'ConfirmationWaiting';
export const EXPIRY_TIME_FORMAT = 'HH:mm';

export const STOP_REASON_KEYS: Readonly<Record<RunStopReason, string | null>> = {
  None: null,
  NoModel: 'ratio.stop.no-model',
  ModelFailed: 'ratio.stop.model-failed',
  RoundLimit: 'ratio.stop.round-limit',
  TimeBudget: 'ratio.stop.time-budget',
  TokenBudget: 'ratio.stop.token-budget',
  RunExpired: 'ratio.stop.run-expired',
  Cancelled: 'ratio.stop.cancelled',
  Interrupted: 'ratio.stop.interrupted',
  OwnValuesUnknown: 'ratio.stop.own-values-unknown',
};

export const FIRST_NOTICE_KIND: ConnectionNoticeKind = 'NoModel';

export const NOTICE_KEYS: Readonly<Record<ConnectionNoticeKind, string>> = {
  NotConnected: 'ratio.notice.not-connected',
  Disabled: 'ratio.notice.disabled',
  NeedsAttention: 'ratio.notice.needs-attention',
  ToolsAwaitReview: 'ratio.notice.tools-await-review',
  NoUsableTools: 'ratio.notice.no-usable-tools',
  NoModel: 'ratio.notice.no-model',
  NotReachable: 'ratio.notice.not-reachable',
};

export const NO_MODEL_AT_HOUSE_KEY = 'ratio.notice.no-model-house';

export type NoticeSection = Exclude<SettingsSection, 'app-link' | 'speech'>;

export const NOTICE_SECTIONS: Readonly<Record<ConnectionNoticeKind, NoticeSection>> = {
  NotConnected: SETTINGS_SECTION_MCP_CLIENT,
  Disabled: SETTINGS_SECTION_MCP_CLIENT,
  NeedsAttention: SETTINGS_SECTION_MCP_CLIENT,
  ToolsAwaitReview: SETTINGS_SECTION_MCP_CLIENT,
  NoUsableTools: SETTINGS_SECTION_MCP_CLIENT,
  NoModel: SETTINGS_SECTION_AI,
  NotReachable: SETTINGS_SECTION_MCP_CLIENT,
};

export const NOTICE_LINK_KEYS: Readonly<Record<NoticeSection, string>> = {
  ai: 'ratio.notice.open-ai',
  'mcp-client': 'ratio.notice.open-mcp-client',
};

export const WORKING_KEY = 'ratio.chat.working';
export const WORKING_CONFIRMED_KEY = 'ratio.chat.working-confirmed';
export const FOLLOW_END_THRESHOLD_PX = 48;

export type DraftNoteKind = 'Ready' | 'AskedBack' | 'LookInDictor';

export const DRAFT_READY = 'Ready' satisfies DraftNoteKind;
export const DRAFT_ASKED_BACK = 'AskedBack' satisfies DraftNoteKind;
export const DRAFT_LOOK_IN = 'LookInDictor' satisfies DraftNoteKind;
export const DRAFT_LOOK_IN_DICTOR_KEY = 'ratio.draft.look-in-dictor';
export const DRAFT_AS_SWITCH = 'switch';
export const DRAFT_AS_LINK = 'link';
export const DRAFT_AS_SENTENCE = 'sentence';
export const DICTOR_LOOPBACK_HOSTS: readonly string[] = ['127.0.0.1', 'localhost', '[::1]'];

/** The words of a note that can lead to its order; without an address it says only `alone`. */
export const DRAFT_KEYS: Readonly<Record<Exclude<DraftNoteKind, 'LookInDictor'>, { title: string; button: string; link: string; alone: string }>> = {
  Ready: { title: 'ratio.draft.written', button: 'ratio.draft.switch', link: 'ratio.draft.open', alone: DRAFT_LOOK_IN_DICTOR_KEY },
  AskedBack: { title: 'ratio.draft.asked-back', button: 'ratio.draft.answer', link: 'ratio.draft.answer-link', alone: 'ratio.draft.asked-back' },
};

export const DICTOR_ORDER_PATH_PREFIX = '/orders/';
/** Under which the page that shows several apps has Dictor. */
export const FRAME_DICTOR_BASE = '/dictor';
/** The name under which that page's chat window asks the main window for an order. */
export const AUDITUS_NOTE_PATH_PREFIX = '/notes/';
export const FRAME_AUDITUS_BASE = '/auditus';
export const AUDITUS_NOTE_PATH_PATTERN = /^\/notes\/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/;
export const NOTE_KEYS = {
  one: { title: 'ratio.note.title', button: 'ratio.note.switch', link: 'ratio.note.link' },
  several: { title: 'ratio.note.title-many', button: 'ratio.note.switch-numbered', link: 'ratio.note.link-numbered' },
} as const;
export const FRAME_CHAT_NOTE_PAGE = 'note';
export const FRAME_CHAT_ORDER_PAGE = 'order';
export const DRAFT_NOT_OPENED_KEY = 'ratio.draft.not-opened-unsaved';

export const LINK_DEFAULT_PORTS: Readonly<Record<string, string>> = { 'http:': '80', 'https:': '443' };

export const DICTOR_ORDER_PATH_PATTERN = /^\/orders\/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/;

export const SUCCESSFUL_CALL_LINES: ReadonlySet<CallLineKind> = new Set<CallLineKind>([
  'Looked', 'WeatherLooked', 'SearchFound', 'WarningsFound', 'WarningsNone',
]);

export const WEB_ADDRESS_PATTERN = /^https?:\/\//i;

export const CALL_LINE_KEYS: Readonly<Record<CallLineKind, string>> = {
  Looked: 'ratio.call-line.looked',
  NoAnswer: 'ratio.call-line.no-answer',
  NoAccess: 'ratio.call-line.no-access',
  AnswerError: 'ratio.call-line.answer-error',
  NotAsked: 'ratio.call-line.not-asked',
  Withheld: 'ratio.call-line.withheld',
  StillWorking: 'ratio.call-line.still-working',
  NoSuchTool: 'ratio.call-line.no-such-tool',
  WriteFailed: 'ratio.call-line.write-failed',
  PartlyWithheld: 'ratio.call-line.partly-withheld',
  NotReached: 'ratio.call-line.not-reached',
  WeatherLooked: 'ratio.call-line.weather-looked',
  SearchFound: 'ratio.call-line.search-found',
  SearchEmpty: 'ratio.call-line.search-empty',
  SearchDailyLimit: 'ratio.call-line.search-daily-limit',
  SearchNoKey: 'ratio.call-line.search-no-key',
  SearchKeyRefused: 'ratio.call-line.search-key-refused',
  SearchServiceLimit: 'ratio.call-line.search-service-limit',
  SearchUnavailable: 'ratio.call-line.search-unavailable',
  SearchInvalid: 'ratio.call-line.search-invalid',
  NeedsAsk: 'ratio.call-line.needs-ask',
  WarningsFound: 'ratio.call-line.warnings-found-many',
  WarningsNone: 'ratio.call-line.warnings-none',
  WarningsFailed: 'ratio.call-line.warnings-failed',
  WarningsLoading: 'ratio.call-line.warnings-loading',
  WarningsNoPlace: 'ratio.call-line.warnings-no-place',
};

export const CALL_NOTICE_KEYS: Readonly<Record<CallNoticeKind, string>> = {
  OutcomeUnknown: 'ratio.call.outcome-unknown',
  NewConfirmationNeeded: 'ratio.call.new-confirmation-needed',
  Refused: 'ratio.call.refused',
  NotReached: 'ratio.call.not-reached',
  NotSent: 'ratio.call.not-sent',
  SearchUnknown: 'ratio.call.search-unknown',
  SearchRepeatRefused: 'ratio.call.search-repeat-refused',
  RepeatedWriteRefused: 'ratio.call.repeated-write-refused',
  JobNoModel: 'ratio.call.job-no-model',
  JobModelFailed: 'ratio.call.job-model-failed',
  JobRoundConflict: 'ratio.call.job-round-conflict',
  DoneReadInApp: 'ratio.call.done-read-in-app',
  JobNotFound: 'ratio.call.job-not-found',
  JobOrderReleased: 'ratio.call.job-order-released',
  JobForeignOrder: 'ratio.call.job-foreign-order',
  JobInsertedValues: 'ratio.call.job-inserted-values',
  JobEmptyText: 'ratio.call.job-empty-text',
};

export const UNKNOWN_JOB_KEY = 'ratio.call.outcome-unknown-job';

export const DECISION_TRACE_KEYS: Readonly<Record<ConfirmationDecision, string>> = {
  Approve: 'ratio.decided.approved',
  Decline: 'ratio.decided.declined',
};

export const ERROR_BUSY_KEY = 'ratio.error.busy';
export const ENTER_KEY = 'Enter';
export const HOSTED_FIELD_ROWS = 1;
export const PAGE_FIELD_ROWS = 6;
export const ERROR_CARD_WAITING_KEY = 'ratio.error.confirmation-waiting';
export const ERROR_MESSAGE_INVALID_KEY = 'ratio.error.message-invalid';
export const ERROR_NOT_FOUND_KEY = 'ratio.error.not-found';
export const ERROR_FAILED_KEY = 'ratio.error.failed';
export const HTTP_BAD_REQUEST = 400;
export const HTTP_NOT_FOUND = 404;
export const HTTP_CONFLICT = 409;
export const HTTP_SERVER_ERROR = 500;
export const CHAT_EMPTY_KEY = 'ratio.chat.empty';
export const CHAT_TITLE_KEY = 'ratio.chat.title';

export const DICTOR_ORDER_PAGE: AppPage = {
  prefix: DICTOR_ORDER_PATH_PREFIX,
  pattern: DICTOR_ORDER_PATH_PATTERN,
  frameBase: FRAME_DICTOR_BASE,
  chatPage: FRAME_CHAT_ORDER_PAGE,
};
export const AUDITUS_NOTE_PAGE: AppPage = {
  prefix: AUDITUS_NOTE_PATH_PREFIX,
  pattern: AUDITUS_NOTE_PATH_PATTERN,
  frameBase: FRAME_AUDITUS_BASE,
  chatPage: FRAME_CHAT_NOTE_PAGE,
};
