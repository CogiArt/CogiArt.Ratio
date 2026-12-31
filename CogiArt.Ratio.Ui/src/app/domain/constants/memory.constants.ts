// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The values of Ratio's memory API as the UI uses them: kinds, origins and states of items and candidates, the memory state of a run,
 * the owner's three decisions on a candidate, the problem codes of a refusal with their texts, the routes, the dose of a conversation's proposals (cards only, a line, one collecting card) with the query parameter that names the conversation on the memory page, how often the page reads a
 * run again while its memory pass runs, the longest text an item may have, the percent base, the four kinds (the two anchored ones are
 * selected by keywords), how the keyword field is split and joined, the keyword limits with their two message keys, and the empty memory part of a run.
 */
import { RunMemory } from '../models/memory/run-memory.interface';

export type MemoryKind = 'Preference' | 'Rule' | 'Project' | 'Decision';
export type MemoryItemOrigin = 'Proposed' | 'OwnerCommand' | 'PastedByCommand';
export type MemoryItemStatus = 'Active' | 'Withdrawn';
export type MemoryCandidateOrigin = 'Proposed' | 'PastedByCommand';
export type MemoryCandidateStatus = 'Waiting' | 'Accepted' | 'Changed' | 'Rejected' | 'Expired';
export type MemoryDose = 'Few' | 'Normal' | 'Many';
export type RunMemoryState = 'None' | 'Pending' | 'Done' | 'NotNoted' | 'Unavailable' | 'Late';
export type MemoryDecision = 'Accept' | 'Change' | 'Reject';
export type MemoryProblemCode = 'TextInvalid' | 'MemoryFull' | 'NotAllowed' | 'Duplicate' | 'ReplacedItemChanged' | 'KeywordsInvalid';

export const DOSE_NORMAL: MemoryDose = 'Normal';
export const DOSE_MANY: MemoryDose = 'Many';
export const MEMORY_CONVERSATION_PARAMETER = 'from';
export const ACCEPT: MemoryDecision = 'Accept';
export const CHANGE: MemoryDecision = 'Change';
export const REJECT: MemoryDecision = 'Reject';
export const ITEM_ACTIVE: MemoryItemStatus = 'Active';
export const ITEM_WITHDRAWN: MemoryItemStatus = 'Withdrawn';
export const ORIGIN_PASTED: MemoryCandidateOrigin = 'PastedByCommand';
export const CANDIDATE_WAITING: MemoryCandidateStatus = 'Waiting';
export const CANDIDATE_REJECTED: MemoryCandidateStatus = 'Rejected';
export const CANDIDATE_EXPIRED: MemoryCandidateStatus = 'Expired';
export const MEMORY_NONE: RunMemoryState = 'None';
export const MEMORY_DONE: RunMemoryState = 'Done';
export const MEMORY_PENDING: RunMemoryState = 'Pending';
export const MEMORY_NOT_NOTED: RunMemoryState = 'NotNoted';
export const MEMORY_UNAVAILABLE: RunMemoryState = 'Unavailable';
export const MEMORY_LATE: RunMemoryState = 'Late';
export const MEMORY_POLL_LIMIT = 90;
export const MEMORY_ITEM_MAX_CHARS = 300;
export const PERCENT = 100;
export const MEMORY_PATH = '/api/memory';
export const RECORD_SEGMENT = 'record';
export const VECTORS_SEGMENT = 'vectors';
export const WAITING_SEGMENT = 'waiting';
export const LOOK_RECOUNT_INTERVAL_MS = 30_000;
export const VECTORS_READY = 'Ready';
export const CANDIDATES_SEGMENT = 'candidates';
export const DECISION_SEGMENT = 'decision';
export const ITEMS_SEGMENT = 'items';
export const WITHDRAW_SEGMENT = 'withdraw';
export const PROBLEM_CODE_FIELD = 'code';
export const RUN_CARD_ID_PREFIX = 'run-';
export const PREFERENCE_KIND: MemoryKind = 'Preference';
export const OWNER_FACT_KEY = 'ratio.memory.kind.owner-fact';
export const MEMORY_KINDS: readonly MemoryKind[] = ['Preference', 'Rule', 'Project', 'Decision'];
export const ANCHORED_KINDS: readonly MemoryKind[] = ['Project', 'Decision'];
export const KEYWORD_SEPARATOR_PATTERN = /[,\n]/;
export const KEYWORD_JOINER = ', ';
export const KEYWORDS_MAX_PER_ITEM = 8;
export const KEYWORD_MIN_CHARS = 2;
export const KEYWORD_MAX_CHARS = 40;
export const KEYWORD_WORD_CHAR_PATTERN = /[\p{L}\p{Nd}\p{Mn}\p{Mc}\p{Me}]/u;
export const KEYWORD_WHITESPACE_PATTERN = /\s+/g;
export const KEYWORD_SPACE = ' ';
export const KEYWORDS_TOO_MANY_KEY = 'ratio.memory.keywords.too-many';
export const KEYWORDS_BAD_KEYWORD_KEY = 'ratio.memory.keywords.bad-keyword';

export const MEMORY_KIND_KEYS: Readonly<Record<MemoryKind, string>> = {
  Preference: 'ratio.memory.kind.preference',
  Rule: 'ratio.memory.kind.rule',
  Project: 'ratio.memory.kind.project',
  Decision: 'ratio.memory.kind.decision',
};

export const MEMORY_ERROR_KEYS: Readonly<Record<MemoryProblemCode, string>> = {
  TextInvalid: 'ratio.memory.error.text-invalid',
  MemoryFull: 'ratio.memory.error.full',
  NotAllowed: 'ratio.memory.error.not-allowed',
  Duplicate: 'ratio.memory.error.duplicate',
  ReplacedItemChanged: 'ratio.memory.error.replaced-changed',
  KeywordsInvalid: 'ratio.memory.error.keywords-invalid',
};

export const MEMORY_ERROR_FULL_ON_PAGE_KEY = 'ratio.memory.error.full-on-page';
export const MEMORY_ERROR_NOT_FOUND_KEY = 'ratio.memory.error.not-found';
export const MEMORY_ERROR_CHANGED_KEY = 'ratio.memory.error.changed-meanwhile';
export const MEMORY_ERROR_FAILED_KEY = 'ratio.memory.error.failed';
export const MEMORY_HTTP_NOT_FOUND = 404;
export const MEMORY_HTTP_CONFLICT = 409;

export const EMPTY_RUN_MEMORY: RunMemory = { state: 'None', activeItems: [], offered: [], stored: [], capReached: false, mayContradict: [], incomplete: false, commandDiscarded: false, checkFailed: false, selectionCapped: false, pastedKeywordsSkipped: false };
