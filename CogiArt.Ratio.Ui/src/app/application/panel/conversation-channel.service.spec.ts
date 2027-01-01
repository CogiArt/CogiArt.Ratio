// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { ConversationBroadcastChannel } from '../../infrastructure/broadcast/conversation-broadcast.channel';
import { ConversationChannelService } from './conversation-channel.service';

const RUN = '11111111-1111-1111-1111-111111111111';
const EARLIER = '22222222-2222-2222-2222-222222222222';

class FakeChannel {
  readonly messages = new Subject<unknown>();
  readonly posted: unknown[] = [];
  post(message: unknown): void {
    this.posted.push(message);
  }
}

describe('ConversationChannelService', () => {
  let channel: FakeChannel;
  let service: ConversationChannelService;
  let heard: unknown[];

  beforeEach(() => {
    channel = new FakeChannel();
    TestBed.configureTestingModule({ providers: [{ provide: ConversationBroadcastChannel, useValue: channel }] });
    service = TestBed.inject(ConversationChannelService);
    heard = [];
    service.accepted.subscribe((run) => heard.push(['accepted', run]));
    service.cleared.subscribe(() => heard.push('cleared'));
    service.closed.subscribe(() => heard.push('closed'));
    service.cardWaiting.subscribe(() => heard.push('card-waiting'));
    service.signedOut.subscribe(() => heard.push('signed-out'));
    service.signedIn.subscribe(() => heard.push('signed-in'));
    service.cardSettled.subscribe(() => heard.push('card-settled'));
    service.speaking.subscribe(() => heard.push('speaking'));
    service.recordingStarted.subscribe((id) => heard.push(['recording-started', id]));
    service.warningUnheard.subscribe((id) => heard.push(['warning-unheard', id]));
    service.warningPlayed.subscribe((id) => heard.push(['warning-played', id]));
    service.recordingEnded.subscribe((id) => heard.push(['recording-ended', id]));
  });

  it('posts only event names and run ids', () => {
    service.announceAccepted(RUN, EARLIER);
    service.announceCleared();
    service.announceClosed();
    service.announceCardWaiting();
    service.announceSignedOut();
    service.announceSignedIn();
    service.announceCardSettled();

    expect(channel.posted).toEqual([
      { type: 'run-accepted', runId: RUN, continuedRunId: EARLIER },
      { type: 'conversation-cleared' },
      { type: 'panel-closed' },
      { type: 'card-waiting' },
      { type: 'signed-out' },
      { type: 'signed-in' },
      { type: 'card-settled' },
    ]);
  });

  it('reports what the other window says', () => {
    channel.messages.next({ type: 'run-accepted', runId: RUN, continuedRunId: null });
    channel.messages.next({ type: 'conversation-cleared' });
    channel.messages.next({ type: 'panel-closed' });
    channel.messages.next({ type: 'card-waiting' });
    channel.messages.next({ type: 'signed-out' });
    channel.messages.next({ type: 'signed-in' });
    channel.messages.next({ type: 'card-settled' });

    expect(heard).toEqual([['accepted', { runId: RUN, continuedRunId: null }], 'cleared', 'closed', 'card-waiting', 'signed-out', 'signed-in', 'card-settled']);
  });

  it('posts the recording announcements with the recorder id and nothing else', () => {
    service.announceSpeaking();
    service.announceRecordingStarted(RUN);
    service.announceRecordingEnded(RUN);

    expect(channel.posted).toEqual([{ type: 'speaking' }, { type: 'recording-started', recorderId: RUN }, { type: 'recording-ended', recorderId: RUN }]);
  });

  it('reports the recording announcements of another window', () => {
    channel.messages.next({ type: 'speaking' });
    channel.messages.next({ type: 'recording-started', recorderId: RUN });
    channel.messages.next({ type: 'recording-ended', recorderId: RUN });

    expect(heard).toEqual(['speaking', ['recording-started', RUN], ['recording-ended', RUN]]);
  });

  it('posts and reports whether a warning was heard, with the run id and nothing else', () => {
    service.announceWarningUnheard(RUN);
    service.announceWarningPlayed(RUN);
    expect(channel.posted).toEqual([{ type: 'warning-unheard', runId: RUN }, { type: 'warning-played', runId: RUN }]);

    channel.messages.next({ type: 'warning-unheard', runId: RUN });
    channel.messages.next({ type: 'warning-played', runId: RUN });
    expect(heard).toEqual([['warning-unheard', RUN], ['warning-played', RUN]]);
  });

  it('asks the other windows for warnings nobody heard, and hears when one asks', () => {
    let asked = 0;
    service.warningAsked.subscribe(() => asked++);
    service.askForWarnings();
    expect(channel.posted).toEqual([{ type: 'warning-asked' }]);
    expect(asked).toBe(0);

    channel.messages.next({ type: 'warning-asked' });
    expect(asked).toBe(1);
  });

  it.each<[string, () => void]>([
    ['another window cleared the conversation', () => channel.messages.next({ type: 'conversation-cleared' })],
    ['another window signed out', () => channel.messages.next({ type: 'signed-out' })],
    ['this window cleared the conversation', () => service.announceCleared()],
    ['this window signed out', () => service.announceSignedOut()],
  ])('says that everything is emptied when %s', (_name, happens) => {
    let emptied = 0;
    service.emptied.subscribe(() => emptied++);

    happens();

    expect(emptied).toBe(1);
  });

  it.each([
    { type: 'warning-unheard' },
    { type: 'warning-unheard', runId: 'x' },
    { type: 'warning-played', runId: 7 },
    { type: 'recording-started' },
    { type: 'recording-started', recorderId: 'x' },
    { type: 'recording-ended', recorderId: 7 },
    null,
    'run-accepted',
    { type: 'other' },
    { type: 'run-accepted' },
    { type: 'run-accepted', runId: '../../x', continuedRunId: null },
    { type: 'run-accepted', runId: RUN, continuedRunId: 'x' },
  ])('ignores %j', (message) => {
    channel.messages.next(message);

    expect(heard).toEqual([]);
  });
});
