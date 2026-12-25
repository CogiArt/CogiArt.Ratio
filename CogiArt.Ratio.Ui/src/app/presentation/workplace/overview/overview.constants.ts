// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import {
  faBookmark,
  faCircleCheck,
  faCircleExclamation,
  faComments,
  faHand,
  faLightbulb,
  faSpinner,
  faTriangleExclamation,
  faWandMagicSparkles,
} from '@fortawesome/free-solid-svg-icons';

export const OVERVIEW_ICONS = {
  waiting: faHand,
  check: faTriangleExclamation,
  suggestions: faLightbulb,
  remembered: faBookmark,
  model: faWandMagicSparkles,
  recent: faComments,
} as const;

export const CONVERSATION_STATE_ICONS = {
  working: faSpinner,
  waiting: faHand,
  check: faTriangleExclamation,
  answered: faCircleCheck,
  stopped: faCircleExclamation,
} as const;

export const STATE_ANSWERED_KEY = 'ratio.overview.recent.state-answered';
export const STATE_STOPPED_KEY = 'ratio.overview.recent.state-stopped';
export const UNTITLED_KEY = 'ratio.overview.recent.untitled';
export const CONVERSATIONS_FAILED_KEY = 'ratio.overview.conversations-failed';
export const MEMORY_FAILED_KEY = 'ratio.overview.memory-failed';
export const MODEL_FAILED_KEY = 'ratio.overview.model.failed';
