// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { KcShellHostService } from '@cogiart/common/core';
import { ConversationsStore } from '../../../application/conversations/conversations.store';
import { EMPTY_RUN_MEMORY } from '../../../domain/constants/memory.constants';
import { CARD_HOLD_MS } from '../../../domain/constants/run.constants';
import { ConversationOverview } from '../../../domain/models/conversations/conversation-overview.interface';
import { RunView } from '../../../domain/models/runs/run-view.interface';
import { provideSectionOutline } from '../../../application/shell/provide-section-outline';
import { fakeArgumentsLayout } from '../../../testing/arguments-layout.testing';
import { conversation } from '../../../testing/conversation-fixtures.testing';
import { FakeSessionState } from '../../../testing/fake-session-state.testing';
import { mountRatioApp, RatioApp } from '../../../testing/ratio-app.testing';
import { memoryCandidate, memoryItem } from '../../../testing/memory-fixtures.testing';
import { composerOf } from '../../../testing/request-composer.testing';
import { ShellComponent } from './shell.component';

const CURRENT = conversation({ id: 'aaaaaaaa-1111-1111-1111-111111111111' });
const OTHER = conversation({
  id: 'bbbbbbbb-2222-2222-2222-222222222222',
  runIds: ['bbbbbbbb-2222-2222-2222-222222222222'],
  current: false,
  closed: false,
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

const waitingRun: RunView = {
  ...answeredRun(WAITING.id, 'Draft it'),
  status: 'AwaitingConfirmation',
  pending: [
    {
      id: 'eeeeeeee-5555-5555-5555-555555555555',
      connectionName: 'Dictor',
      toolName: 'create_draft',
      title: null,
      arguments: '{}',
      expiresUtc: WAITING.decideByUtc!,
      earlierCallMayHaveRun: false,
    },
  ],
};

const HOLD_SPEC_TIMEOUT_MS = 20_000;
const held = (): Promise<void> => new Promise((resolve) => setTimeout(resolve, CARD_HOLD_MS + 50));
const http = (): HttpTestingController => TestBed.inject(HttpTestingController);
const settle = async (app: RatioApp): Promise<void> => {
  app.fixture.detectChanges();
  await app.fixture.whenStable();
  app.fixture.detectChanges();
};

async function open(conversations: readonly ConversationOverview[], url = '/ratio'): Promise<RatioApp> {
  const app = await mountRatioApp(new FakeSessionState('SignedIn'), url, [provideSectionOutline()]);
  for (const request of http().match('/api/conversations')) request.flush({ conversations, keptDays: 30 });
  await settle(app);
  return app;
}

const cards = (app: RatioApp): string[] =>
  Array.from(app.element.querySelectorAll('ratio-conversation-list kc-note-card h2')).map((title) => title.textContent!.trim());
const conversationShown = (app: RatioApp): boolean => !(app.element.querySelector('#ratio-conversation') as HTMLElement).hidden;

describe('ShellComponent, the start page', () => {
  let restoreLayout: () => void;

  beforeEach(() => {
    restoreLayout = fakeArgumentsLayout();
  });

  afterEach(() => restoreLayout());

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

  it('shows a finished other conversation to read and keeps the input, which sends into the current one', async () => {
    const app = await open([CURRENT, OTHER]);
    (app.element.querySelectorAll('.ratio-conversation-open')[1] as HTMLButtonElement).click();
    await settle(app);
    http().expectOne((request) => request.url === `/api/runs/${OTHER.id}`).flush(answeredRun(OTHER.id, 'An older subject'));
    await settle(app);
    expect(app.element.querySelector('ratio-past-conversation #ratio-past-log')?.textContent).toContain('An older subject');
    expect((app.element.querySelector('ratio-request-composer') as HTMLElement).closest('[hidden]')).toBeNull();
    expect(conversationShown(app)).toBe(false);

    composerOf(app.fixture).draft.set('A new question');
    app.fixture.detectChanges();
    (app.element.querySelector('.kc-bar-send') as HTMLButtonElement).click();
    http().expectOne('/api/runs').flush(answeredRun('ffffffff-6666-6666-6666-666666666666', 'A new question'));
    await settle(app);

    expect(app.router.url).toBe('/ratio?conversation=current');
    expect(conversationShown(app)).toBe(true);  });

  it('says so when a conversation of the address is gone', async () => {
    const app = await open([CURRENT], '/ratio?conversation=dddddddd-4444-4444-4444-444444444444');
    expect(app.element.querySelector('#ratio-past-gone')).not.toBeNull();
  });

  it('opens a waiting conversation at once when the app starts, and lists it first afterwards', async () => {
    const app = await open([WAITING, OTHER]);
    expect(app.router.url).toBe('/ratio?conversation=current');
    expect(conversationShown(app)).toBe(true);
    await app.go('/ratio');
    for (const request of http().match('/api/conversations')) request.flush({ conversations: [WAITING, OTHER], keptDays: 30 });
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
    for (const request of http().match('/api/conversations')) request.flush({ conversations: [WAITING, OTHER], keptDays: 30 });
    await settle(app);
    expect(app.router.url).toBe('/ratio');
    expect(cards(app)).toEqual(['What came in today?']);
  });

  it('opens a waiting conversation from the bell', async () => {
    const app = await open([WAITING], '/ratio?conversation=current');
    await app.go('/settings');
    (app.element.querySelector('.kc-frame-bell') as HTMLButtonElement).click();
    await settle(app);
    (app.element.querySelector('.ratio-attention-waiting') as HTMLAnchorElement).click();
    await settle(app);
    expect(app.router.url).toBe('/ratio?conversation=current');
  });

  it('holds the buttons of a waiting card again when it is opened from the list or the bell', async () => {
    const app = await open([WAITING], '/ratio?conversation=current');
    const answerRestore = async (): Promise<void> => {
      for (const request of http().match('/api/runs/current')) request.flush({ runIds: [WAITING.id] });
      await settle(app);
      for (const request of http().match((sent) => sent.url === `/api/runs/${WAITING.id}`)) request.flush(waitingRun);
      await settle(app);
    };
    await answerRestore();
    const approve = () => app.element.querySelector('.ratio-confirm-approve') as HTMLButtonElement;
    const openings = [
      async () => (app.element.querySelector('.ratio-conversation-open') as HTMLButtonElement).click(),
      async () => {
        (app.element.querySelector('.kc-frame-bell') as HTMLButtonElement).click();
        await settle(app);
        (app.element.querySelector('.ratio-attention-waiting') as HTMLAnchorElement).click();
      },
    ];
    for (const openIt of openings) {
      await app.go('/ratio');
      for (const request of http().match('/api/conversations')) request.flush({ conversations: [WAITING], keptDays: 30 });
      await held();
      await settle(app);
      expect(approve().disabled).toBe(false);
      expect(approve().getAttribute('aria-disabled')).toBeNull();
      await openIt();
      await settle(app);
      await answerRestore();
      expect(approve().disabled).toBe(true);
      expect(document.activeElement).not.toBe(approve());
      await held();
      await settle(app);
      expect(approve().disabled).toBe(false);
      expect(approve().getAttribute('aria-disabled')).toBeNull();
    }
  }, HOLD_SPEC_TIMEOUT_MS);

  it('asks before the search of the header or the bell leave unsaved input of a page', async () => {
    const app = await open([WAITING], '/ratio?conversation=current');
    await app.go('/memory');
    app.element.querySelector('ratio-memory-page')!.appendChild(document.createElement('textarea'));
    const leave = async (act: () => void): Promise<void> => {
      act();
      app.fixture.detectChanges();
      await new Promise((resolve) => setTimeout(resolve));
      expect(document.querySelector('ngb-modal-window')).not.toBeNull();
      expect(app.router.url).toBe('/memory');
    };
    await leave(() => {
      const search = app.element.querySelector('.kc-frame-search input') as HTMLInputElement;
      search.value = 'a';
      search.dispatchEvent(new Event('input'));
    });
    TestBed.inject(NgbModal).dismissAll();
    await settle(app);
    (app.element.querySelector('.kc-frame-bell') as HTMLButtonElement).click();
    await settle(app);
    await leave(() => (app.element.querySelector('.ratio-attention-waiting') as HTMLAnchorElement).click());
    TestBed.inject(NgbModal).dismissAll();
  });

  it('keeps the unsent words over the list and a past conversation', async () => {
    const app = await open([CURRENT, OTHER], '/ratio?conversation=current');
    composerOf(app.fixture).draft.set('unsent words');
    await app.go('/ratio');
    (app.element.querySelectorAll('.ratio-conversation-open')[1] as HTMLButtonElement).click();
    await settle(app);
    await app.go('/ratio?conversation=current');
    expect(composerOf(app.fixture).draft()).toBe('unsent words');
  });

  it('shows no request input in the list and in a past conversation inside the client shell', async () => {
    const hosted = [{ provide: KcShellHostService, useValue: { isHosted: signal(true), contract: signal(1) } }];
    const app = await mountRatioApp(new FakeSessionState('SignedIn'), '/ratio', hosted);
    for (const request of http().match('/api/conversations')) request.flush({ conversations: [CURRENT, OTHER], keptDays: 30 });
    await settle(app);
    expect(app.element.querySelector('ratio-conversation-list')).not.toBeNull();
    expect(app.element.querySelector('ratio-request-composer')).toBeNull();
    (app.element.querySelectorAll('.ratio-conversation-open')[1] as HTMLButtonElement).click();
    await settle(app);
    expect(app.element.querySelector('ratio-past-conversation')).not.toBeNull();
    expect(app.element.querySelector('ratio-request-composer')).toBeNull();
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

  const soon = async (app: RatioApp): Promise<void> => {
    for (let turn = 0; turn < 3; turn++) {
      await new Promise((resolve) => setTimeout(resolve));
      app.fixture.detectChanges();
    }
  };
  const newButton = (app: RatioApp) => app.element.querySelector('#ratio-chat-new') as HTMLButtonElement;
  const answerCurrent = async (app: RatioApp, run: RunView): Promise<void> => {
    for (const request of http().match('/api/runs/current')) request.flush({ runIds: [run.id] });
    await settle(app);
    for (const request of http().match((sent) => sent.url === `/api/runs/${run.id}`)) request.flush(run);
    await settle(app);
  };
  const openFromBell = async (app: RatioApp): Promise<void> => {
    (app.element.querySelector('.kc-frame-bell') as HTMLButtonElement).click();
    await settle(app);
    (app.element.querySelector('.ratio-attention-waiting') as HTMLAnchorElement).click();
    await soon(app);
  };

  it('holds New conversation and the memory buttons after an opening from the list, so a double-click hits nothing', async () => {
    const answered: RunView = {
      ...answeredRun(CURRENT.id, 'Remember this'),
      memory: { ...EMPTY_RUN_MEMORY, state: 'Done', offered: [memoryCandidate()], stored: [memoryItem()] },
    };
    const app = await open([CURRENT]);
    await answerCurrent(app, answered);
    const buttons = () => [
      newButton(app),
      ...['.ratio-memory-accept', '.ratio-memory-reject', '.ratio-memory-withdraw'].map((selector) => app.element.querySelector(selector) as HTMLButtonElement),
    ];
    await held();
    await settle(app);
    expect(buttons().map((button) => button.disabled)).toEqual([false, false, false, false]);

    (app.element.querySelector('.ratio-conversation-open') as HTMLButtonElement).click();
    newButton(app).click();
    await soon(app);
    expect(buttons().map((button) => button.disabled)).toEqual([true, true, true, true]);
    await answerCurrent(app, answered);
    http().expectNone('/api/runs/current/close');
    await held();
    await settle(app);
    expect(buttons().map((button) => button.disabled)).toEqual([false, false, false, false]);
  }, HOLD_SPEC_TIMEOUT_MS);

  it('holds New conversation, Cancel and the card buttons when the bell opens the conversation already shown', async () => {
    const hosted = [{ provide: KcShellHostService, useValue: { isHosted: signal(true), contract: signal(1) } }, provideSectionOutline()];
    const app = await mountRatioApp(new FakeSessionState('SignedIn'), '/ratio?conversation=current', hosted);
    for (const request of http().match('/api/conversations')) request.flush({ conversations: [WAITING], keptDays: 30 });
    await settle(app);
    await answerCurrent(app, waitingRun);
    const buttons = () =>
      ['#ratio-chat-new', '#ratio-chat-cancel', '.ratio-confirm-approve'].map((selector) => app.element.querySelector(selector) as HTMLButtonElement);
    await held();
    await settle(app);
    expect(buttons().map((button) => button.disabled)).toEqual([false, false, false]);
    expect(app.element.querySelector('.ratio-confirm-approve')!.getAttribute('aria-disabled')).toBeNull();

    await openFromBell(app);
    expect(buttons().map((button) => button.disabled)).toEqual([true, true, true]);
    await held();
    await settle(app);
    expect(buttons().map((button) => button.disabled)).toEqual([false, false, false]);
    expect(app.element.querySelector('.ratio-confirm-approve')!.getAttribute('aria-disabled')).toBeNull();
  }, HOLD_SPEC_TIMEOUT_MS);

  it('holds again when the opening waited for the leave question', async () => {
    const app = await open([WAITING], '/ratio?conversation=current');
    await answerCurrent(app, waitingRun);
    await app.go('/memory');
    app.element.querySelector('ratio-memory-page')!.appendChild(document.createElement('textarea'));
    await openFromBell(app);
    await held();
    (document.querySelector('ngb-modal-window .btn-danger') as HTMLButtonElement).click();
    await soon(app);
    expect(app.router.url).toBe('/ratio?conversation=current');
    expect(newButton(app).disabled).toBe(true);
  }, HOLD_SPEC_TIMEOUT_MS);

  it('does not flip the list by itself after the app started on another page with a failed first read', async () => {
    const app = await mountRatioApp(new FakeSessionState('SignedIn'), '/settings');
    for (const request of http().match('/api/conversations')) request.flush('', { status: 500, statusText: 'Error' });
    await settle(app);
    await app.go('/ratio');
    expect(app.element.querySelector('#ratio-conversations-error')).not.toBeNull();
    expect(conversationShown(app)).toBe(false);
  });

  it('still redirects to an unfinished conversation when a later read overtakes the first one', async () => {
    const app = await mountRatioApp(new FakeSessionState('SignedIn'), '/ratio');
    document.dispatchEvent(new Event('visibilitychange'));
    for (const request of http().match('/api/conversations')) request.flush({ conversations: [WAITING], keptDays: 30 });
    await settle(app);
    expect(app.router.url).toBe('/ratio?conversation=current');
  });

  it('does not leave the conversation by itself when a later read succeeds after the first one failed', async () => {
    const app = await mountRatioApp(new FakeSessionState('SignedIn'), '/ratio');
    for (const request of http().match('/api/conversations')) request.flush('', { status: 500, statusText: 'Error' });
    await settle(app);
    document.dispatchEvent(new Event('visibilitychange'));
    for (const request of http().match('/api/conversations')) request.flush({ conversations: [CURRENT], keptDays: 30 });
    await settle(app);
    expect(conversationShown(app)).toBe(true);
  });

  it('says a past conversation could not be read and reads it again on request, but says gone only when not found', async () => {
    const app = await open([CURRENT, OTHER], `/ratio?conversation=${OTHER.id}`);
    const run = () => http().expectOne((request) => request.url === `/api/runs/${OTHER.id}`);
    run().flush('', { status: 500, statusText: 'Error' });
    await settle(app);
    expect(app.element.querySelector('#ratio-past-gone')).toBeNull();
    (app.element.querySelector('#ratio-past-unreadable button') as HTMLButtonElement).click();
    await settle(app);
    run().flush(answeredRun(OTHER.id, 'An older subject'));
    await settle(app);
    expect(app.element.querySelector('#ratio-past-unreadable')).toBeNull();
    expect(app.element.querySelector('#ratio-past-log')?.textContent).toContain('An older subject');
  });

  it('says a past conversation is gone when the server does not know its run', async () => {
    const app = await open([CURRENT, OTHER], `/ratio?conversation=${OTHER.id}`);
    http().expectOne((request) => request.url === `/api/runs/${OTHER.id}`).flush('', { status: 404, statusText: 'Not Found' });
    await settle(app);
    expect(app.element.querySelector('#ratio-past-gone')).not.toBeNull();
    expect(app.element.querySelector('#ratio-past-unreadable')).toBeNull();
  });

  const place = (app: RatioApp) => app.element.querySelector('#kc-frame-nav-main') as HTMLAnchorElement;
  const CONVERSATIONS = 'ratio.nav.main';
  const BACK = 'ratio.nav.back-to-conversation';

  it.each(['current', OTHER.id])('leads from another page back to the conversation left open (%s), and from there to the list', async (left) => {
    const app = await open([CURRENT, OTHER], `/ratio?conversation=${left}`);
    expect([place(app).getAttribute('href'), place(app).getAttribute('aria-label')]).toEqual(['/ratio', CONVERSATIONS]);
    await app.go('/memory');
    expect(place(app).getAttribute('aria-label')).toBe(BACK);
    place(app).click();
    await settle(app);
    expect(app.router.url).toBe(`/ratio?conversation=${left}`);

    expect(place(app).getAttribute('aria-label')).toBe(CONVERSATIONS);
    place(app).click();
    await settle(app);
    expect(app.router.url).toBe('/ratio');
  });

  it('leads from another page to the list where the list was left, or the conversation is gone', async () => {
    const app = await open([CURRENT, OTHER]);
    await app.go('/memory');
    expect([place(app).getAttribute('href'), place(app).getAttribute('aria-label')]).toEqual(['/ratio', CONVERSATIONS]);

    await app.go(`/ratio?conversation=${OTHER.id}`);
    await app.go('/memory');
    expect(place(app).getAttribute('aria-label')).toBe(BACK);
    TestBed.inject(ConversationsStore).conversations.set([CURRENT]);
    await settle(app);
    expect([place(app).getAttribute('href'), place(app).getAttribute('aria-label')]).toEqual(['/ratio', CONVERSATIONS]);
  });

  it('remembers no conversation after a sign-out in another window', async () => {
    const app = await open([CURRENT, OTHER], `/ratio?conversation=${OTHER.id}`);
    await app.go('/memory');
    const shell = app.fixture.debugElement.query(By.directive(ShellComponent)).componentInstance as unknown as { forget(): void };
    shell.forget();
    TestBed.inject(ConversationsStore).conversations.set([CURRENT, OTHER]);
    await settle(app);
    expect([place(app).getAttribute('href'), place(app).getAttribute('aria-label')]).toEqual(['/ratio', CONVERSATIONS]);
  });

  it('forgets the conversations when the session ends', async () => {
    const app = await open([CURRENT, OTHER]);
    const store = TestBed.inject(ConversationsStore);
    app.session.set('SignedOut');
    await settle(app);
    expect(store.conversations()).toEqual([]);
    expect(store.loaded()).toBe(false);
  });
});
