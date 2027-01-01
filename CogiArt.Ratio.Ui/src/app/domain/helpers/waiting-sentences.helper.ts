// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The sentences that say which tools of an app wait for the owner and what does not work until then: one of its own for each tool
 * Ratio knows by name, one for all others together.
 * @param app - The connection's name
 * @param tools - The waiting tools
 */
import { WAITING_OTHER_KEY, WAITING_TOOL_KEYS } from '../constants/waiting-tools.constants';
import { WaitingSentence } from '../models/runs/waiting-sentence.interface';
import { WaitingTool } from '../models/runs/waiting-tool.interface';

const TITLE_SEPARATOR = ', ';

export function waitingSentences(app: string, tools: readonly WaitingTool[]): WaitingSentence[] {
  const known = tools.filter((tool) => tool.name in WAITING_TOOL_KEYS).map((tool) => ({ key: WAITING_TOOL_KEYS[tool.name], params: { app } }));
  const others = tools.filter((tool) => !(tool.name in WAITING_TOOL_KEYS)).map((tool) => tool.title);
  return others.length === 0 ? known : [...known, { key: WAITING_OTHER_KEY, params: { app, tools: others.join(TITLE_SEPARATOR) } }];
}
