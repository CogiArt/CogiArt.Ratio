// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RunMemory } from '../memory/run-memory.interface';
import { CallLine } from './call-line.interface';
import { CallNotice } from './call-notice.interface';
import { ConnectionNotice } from './connection-notice.interface';
import { ReadNote } from './read-note.interface';
import { DraftNote } from './draft-note.interface';
import { PageWish } from './page-wish.interface';
import { PendingConfirmation } from './pending-confirmation.interface';
import { ReadableNames } from './readable-names.type';
import { RunMessage } from './run-message.interface';
import { RunStatus, RunStopReason } from '../../constants/run.constants';

export interface RunView {
  id: string;
  conversationId?: string;
  aboutMeOffered?: boolean;
  status: RunStatus;
  stopReason: RunStopReason;
  messages: RunMessage[];
  messageCount: number;
  pending: PendingConfirmation[];
  notices: ConnectionNotice[];
  callNotices: CallNotice[];
  calls?: CallLine[];
  memory: RunMemory;
  sequence?: number;
  foreignContent?: boolean;
  drafts?: DraftNote[];
  readNotes?: ReadNote[];
  names?: ReadableNames;
  helpDropped?: boolean;
  pageWish?: PageWish;
}
