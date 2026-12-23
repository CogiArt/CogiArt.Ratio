// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { EMPTY_RUN_MEMORY } from '../../../domain/constants/memory.constants';
import { ConversationOverview } from '../../../domain/models/conversations/conversation-overview.interface';
import { RunView } from '../../../domain/models/runs/run-view.interface';
import { conversation } from '../../../testing/conversation-fixtures.testing';
import { FakeSessionState } from '../../../testing/fake-session-state.testing';
import { mountRatioApp, RatioApp } from '../../../testing/ratio-app.testing';

const CURRENT = conversation({ id: 'aaaaaaaa-1111-1111-1111-111111111111' });
const OTHER = conversation({
  id: 'bbbbbbbb-2222-2222-2222-222222222222',
  runIds: ['bbbbbbbb-2222-2222-2222-222222222222'],
  current: false,
  title: 'An older subject',
  searchText: 'An older subject',
});
const WAITING = conversation({
  id: 'cccccccc-3333-3333-3333-333333333333',
  runIds: ['cccccccc-3333-3333-3333-333333333333'],
  status: 'AwaitingConfirmation',
  asksToWrite: true,
  waitingApp: 'Dictor',
  decideByUtc: new Date(Date.now() + 600_000).toISOString(),
});

const answeredRun = (id: string, text: string): RunView => ({
  id,
  status: 'Answered',
  stopReason: 'None',
  messages: [{ role: 'Owner', text, segments: [] }],
  messageCount: 1,
  pending: [],
  notices: [],
  callNotices: [],
  memory: EMPTY_RUN_MEMORY,
});

const http = (): HttpTestingController => TestBed.inject(HttpTestingController);
const settle = async (app: RatioApp): Promise<void> => {
  app.fixture.detectChanges();
  await app.fixture.whenStable();
  app.fixture.detectChanges();
};

async function open(conversations: readonly ConversationOverview[], url = '/ratio'): Promise<RatioApp> {
  const app = await mountRatioApp(new FakeSessionState('SignedIn'), url);
  for (const request of http().match('/api/conversations')) request.flush({ conversations, keptMinutes: 30 });
  await settle(app);
  return app;
}

const cards = (app: RatioApp): string[] =>
  Array.from(app.element.querySelectorAll('ratio-conversation-list kc-note-card h2')).map((title) => title.textContent!.trim());
const conversationShown = (app: RatioApp): boolean => !(app.element.querySelector('#ratio-conversation') as HTMLElement).hidden;

describe('ShellComponent, the start page', () => {
  it('shows one card per conversation with its chips and no way to decide on the card', async () => {
    const app = await open([CURRENT, OTHER]);
    expect(cards(app)).toEqual(['What came in today?', 'An older subject']);
    expect(conversationShown(app)).toBe(false);
    expect(app.element.querySelector('ratio-conversation-list .ratio-confirm-approve')).toBeNull();
    expect(app.element.querySelector('ratio-conversation-list .chip')?.textContent?.trim()).toBe('ratio.conversations.chip.done');
    expect(app.element.querySelector('#ratio-conversations-kept')?.textContent?.trim()).toBe('ratio.conversations.kept');
    expect(app.element.querySelector('ratio-request-composer')).not.toBeNull();
  });

  it('opens the current conversation from its card and focuses no button by itself', async () => {
    const app = await open([CURRENT]);
    (app.element.querySelector('.ratio-conversation-open') as HTMLButtonElement).click();
    await settle(app);
    expect(app.router.url).toBe('/ratio?conversation=current');
    expect(conversationShown(app)).toBe(true);
    expect(app.element.querySelector('ratio-conversation-list')).toBeNull();
    expect(document.activeElement?.tagName).not.toBe('BUTTON');
  });

  it('shows a finished other conversation to read, without a request input', async () => {
    const app = await open([CURRENT, OTHER]);
    (app.element.querySelectorAll('.ratio-conversation-open')[1] as HTMLButtonElement).click();
    await settle(app);
    http().expectOne((request) => request.url === `/api/runs/${OTHER.id}`).flush(answeredRun(OTHER.id, 'An older subject'));
    await settle(app);
    expect(app.element.querySelector('ratio-past-conversation #ratio-past-log')?.textContent).toContain('An older subject');
    expect((app.element.querySelector('ratio-request-composer') as HTMLElement).hidden).toBe(true);
    expect(conversationShown(app)).toBe(false);
  });

  it('says so when a conversation of the address is gone', async () => {
    const app = await open([CURRENT], '/ratio?conversation=dddddddd-4444-4444-4444-444444444444');
    expect(app.element.querySelector('#ratio-past-gone')).not.toBeNull();
  });

  it('opens a waiting conversation at once when the app starts, and lists it first afterwards', async () => {
    const app = await open([WAITING, OTHER]);
    expect(app.router.url).toBe('/ratio?conversation=current');
    expect(conversationShown(app)).toBe(true);
    await app.go('/ratio');
    for (const request of http().match('/api/conversations')) request.flush({ conversations: [WAITING, OTHER], keptMinutes: 30 });
    await settle(app);
    expect(app.router.url).toBe('/ratio');
    expect(cards(app).length).toBe(2);
    expect(app.element.querySelector('.ratio-chip-waiting')?.textContent?.trim()).toBe('ratio.conversations.chip.waiting');
  });

  it('keeps a waiting conversation through search and filter and counts it on the bell', async () => {
    const app = await open([WAITING, OTHER], '/ratio?conversation=current');
    expect(app.element.querySelector('.kc-frame-badge')?.textContent?.trim()).toBe('1');
    const search = app.element.querySelector('.kc-frame-search input') as HTMLInputElement;
    search.value = 'nothing like it';
    search.dispatchEvent(new Event('input'));
    await settle(app);
    for (const request of http().match('/api/conversations')) request.flush({ conversations: [WAITING, OTHER], keptMinutes: 30 });
    await settle(app);
    expect(app.router.url).toBe('/ratio');
    expect(cards(app)).toEqual(['What came in today?']);
  });

  it('opens a waiting conversation from the bell', async () => {
    const app = await open([WAITING], '/ratio?conversation=current');
    await app.go('/settings');
    (app.element.querySelector('.kc-frame-bell') as HTMLButtonElement).click();
    await settle(app);
    (app.element.querySelector('.ratio-attention-waiting') as HTMLButtonElement).click();
    await settle(app);
    expect(app.router.url).toBe('/ratio?conversation=current');
  });

  it('counts what is missing on the bell also when another page opens first', async () => {
    const app = await open([], '/settings');
    for (const request of http().match('/api/readiness')) request.flush({ notices: [{ kind: 'NoModel', app: '' }] });
    await settle(app);
    expect(app.element.querySelector('.kc-frame-badge')?.textContent?.trim()).toBe('1');
  });

  it('shows the current conversation when the list cannot be read', async () => {
    const app = await mountRatioApp(new FakeSessionState('SignedIn'), '/ratio');
    for (const request of http().match('/api/conversations')) request.flush('', { status: 500, statusText: 'Error' });
    await settle(app);
    expect(conversationShown(app)).toBe(true);
  });
});
