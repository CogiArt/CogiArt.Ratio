// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The official severe-weather warnings: the kinds of their lines, the words of their sentences and the official channels.
 */
import { CallLineKind } from './run.constants';

export const WARNINGS_FOUND: CallLineKind = 'WarningsFound';
export const WARNINGS_NONE: CallLineKind = 'WarningsNone';
export const WARNINGS_FAILED: CallLineKind = 'WarningsFailed';
export const WARNING_LINES: ReadonlySet<CallLineKind> = new Set<CallLineKind>([
  'WarningsFound',
  'WarningsNone',
  'WarningsFailed',
  'WarningsLoading',
  'WarningsNoPlace',
]);

export const WARNINGS_FOUND_ONE_KEY = 'ratio.call-line.warnings-found-one';
export const WARNING_COLOURS: ReadonlySet<string> = new Set(['green', 'yellow', 'orange', 'red']);
export const WARNING_FALLBACK_LANGUAGE = 'en';
export const WARNING_KEY_PREFIX = 'ratio.warnings.';
export const WARNING_MISSING_KEY = 'ratio.warnings.missing';

export const SPOKEN_WARNING_KEYS = {
  foundOne: 'ratio.voice.warnings-found-one',
  foundMany: 'ratio.voice.warnings-found-many',
  level: 'ratio.voice.warning-level',
  noLevel: 'ratio.voice.warning-no-level',
  onScreen: 'ratio.voice.warnings-on-screen',
} as const;
