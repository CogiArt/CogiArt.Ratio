// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { conversation } from '../../testing/conversation-fixtures.testing';
import { chipsOf, sentenceOf, todoOf, visibleConversations } from './conversation-card.helper';

const keys = (value: Parameters<typeof conversation>[0]): string[] => chipsOf(conversation(value)).map((chip) => chip.key);

describe('conversation cards', () => {
  it('tells a waiting conversation with its app and what to do', () => {
    const waiting = { status: 'AwaitingConfirmation', asksToWrite: true, waitingApp: 'Dictor' } as const;
    expect(keys(waiting)).toEqual(['ratio.conversations.chip.waiting', 'ratio.conversations.chip.order']);
    expect(sentenceOf(conversation(waiting))).toEqual({ key: 'ratio.conversations.sentence.waiting', app: 'Dictor' });
    expect(todoOf(conversation(waiting))).toEqual({ key: 'ratio.conversations.todo.decide', app: 'Dictor' });
  });

  it('says done only when answered with nothing left open', () => {
    expect(keys({})).toEqual(['ratio.conversations.chip.done']);
    expect(keys({ somethingNotDone: true })).toEqual(['ratio.conversations.chip.not-done']);
    expect(keys({ checkApps: ['Dictor'] })).toEqual(['ratio.conversations.chip.check']);
    expect(todoOf(conversation({ checkApps: ['Dictor', 'Auditus'] }))).toEqual({ key: 'ratio.conversations.todo.check', app: 'Dictor, Auditus' });
    expect(todoOf(conversation({}))).toBeNull();
  });

  it('tells a working and a stopped conversation by their state, never by an older answer', () => {
    expect(sentenceOf(conversation({ status: 'Working', answer: 'Older answer' }))).toEqual({ key: 'ratio.conversations.sentence.working', app: '' });
    expect(sentenceOf(conversation({ status: 'Stopped', stopReason: 'RoundLimit', answer: 'Older answer' }))).toEqual({
      key: 'ratio.stop.round-limit',
      app: '',
    });
    expect(keys({ status: 'Stopped', stopReason: 'Cancelled' })).toEqual(['ratio.conversations.chip.cancelled']);
    expect(todoOf(conversation({ status: 'Stopped', stopReason: 'Cancelled' }))).toBeNull();
    expect(todoOf(conversation({ status: 'Stopped', stopReason: 'ModelFailed' }))?.key).toBe('ratio.conversations.todo.ask-again');
  });

  it('never filters or searches away a conversation that waits or works', () => {
    const waiting = conversation({ id: 'w', status: 'AwaitingConfirmation', searchText: 'aaa' });
    const working = conversation({ id: 'r', status: 'Working', searchText: 'bbb' });
    const done = conversation({ id: 'd', searchText: 'Spitex draft' });
    const all = [waiting, working, done];

    expect(visibleConversations(all, 'nothing like it', 'done').map((item) => item.id)).toEqual(['w', 'r']);
    expect(visibleConversations(all, 'spitex', 'all').map((item) => item.id)).toEqual(['w', 'r', 'd']);
    expect(visibleConversations(all, '', 'orders').map((item) => item.id)).toEqual(['w', 'r']);
    expect(visibleConversations(all, '', 'done').map((item) => item.id)).toEqual(['w', 'r', 'd']);
  });
});
