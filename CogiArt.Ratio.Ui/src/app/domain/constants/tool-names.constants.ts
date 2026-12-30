// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The names Ratio shows in the owner's language for the tools it knows of Dictor and Auditus, by the tool's name in the app. A tool that
 * is not listed is shown with its own name, in quotes where the sentence has none.
 */
export const TOOL_NAME_KEYS: Readonly<Record<string, string>> = {
  create_draft: 'ratio.tool.create_draft',
  search_web: 'ratio.tool.search_web',
  get_warnings: 'ratio.tool.get_warnings',
  revise_draft: 'ratio.tool.revise_draft',
  get_writing_result: 'ratio.tool.get_writing_result',
  list_drafts: 'ratio.tool.list_drafts',
  get_draft: 'ratio.tool.get_draft',
  list_notes: 'ratio.tool.list_notes',
  count_notes: 'ratio.tool.count_notes',
  get_note: 'ratio.tool.get_note',
  list_failed_messages: 'ratio.tool.list_failed_messages',
  list_bulk_messages: 'ratio.tool.list_bulk_messages',
  search_notes: 'ratio.tool.search_notes',
  list_accounts: 'ratio.tool.list_accounts',
  get_pipeline_status: 'ratio.tool.get_pipeline_status',
  get_token_budget: 'ratio.tool.get_token_budget',
  get_assistant_state: 'ratio.tool.get_assistant_state',
  explain_auditus: 'ratio.tool.explain_auditus',
};

export const UNKNOWN_TOOL_NAME_KEY = 'ratio.tool.unknown';