// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Provider } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { SessionStateService } from '@cogiart/common/auth';
import { KcItemJumpService } from '@cogiart/common/frame';
import { cardsMoved } from '../../../application/runs/card-positions.helper';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { RunView } from '../../../domain/models/runs/run-view.interface';
import { FakeSessionState, sessionState } from '../../../testing/fake-session-state.testing';
import { answeredRun, CARD_A, RUN_A, RUN_B, waitingRun } from '../../../testing/run-fixtures.testing';
import { hostedShellHost } from '../../../testing/shell-host.testing';
import { ConversationLogComponent } from './conversation-log.component';

const ORDER = '6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b';
const URL_A = `http://127.0.0.1:5090/orders/${ORDER}`;
const SENTENCE = 'ratio.draft.look-in-dictor';
const DISPLAYS = '.ratio-draft-open, .ratio-draft-jump, .ratio-draft-note';

const ready = (url: string | null): RunView => ({ ...answeredRun(RUN_A, 1), drafts: [{ kind: 'Ready', url }] });

describe('the notes about drafts in Dictor', () => {
  let session: FakeSessionState;

  const serverMode = (value: boolean): void => session.state.set({ ...sessionState('SignedIn'), serverMode: value });

  const jumps = (offered = true, accepts = true) => ({ offered: vi.fn(() => offered), jump: vi.fn(() => accepts) });

  const hosted = (fake: ReturnType<typeof jumps>): Provider[] => [hostedShellHost(), { provide: KcItemJumpService, useValue: fake }];

  beforeEach(() => {
    session = new FakeSessionState();
    serverMode(false);
  });

  function render(run: RunView, providers: Provider[] = []) {
    TestBed.configureTestingModule({
      imports: [ConversationLogComponent, TranslateModule.forRoot()],
      providers: [provideHttpClient(), provideHttpClientTesting(), RunConversationService, { provide: SessionStateService, useValue: session }, ...providers],
    });
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', { 'ratio.draft.open': 'open ({{address}})' }, true);
    translate.use('en');
    const fixture = TestBed.createComponent(ConversationLogComponent);
    const conversation = TestBed.inject(RunConversationService);
    conversation.append(run);
    const update = (): void => {
      TestBed.tick();
      fixture.detectChanges();
    };
    update();
    const element = fixture.nativeElement as HTMLElement;
    return {
      element,
      conversation,
      update,
      link: () => element.querySelector<HTMLAnchorElement>('.ratio-draft-open'),
      button: () => element.querySelector<HTMLButtonElement>('.ratio-draft-jump'),
      sentence: () => element.querySelector('.ratio-draft-note')?.textContent?.trim() ?? null,
      displays: () => element.querySelectorAll(DISPLAYS).length,
    };
  }

  it('offers the draft in a new tab without opener or referrer in a browser in the local mode', () => {
    const view = render(ready(URL_A));
    const link = view.link()!;

    expect(view.displays()).toBe(1);
    expect(link.textContent?.trim()).toBe('open (127.0.0.1:5090)');
    expect(link.getAttribute('href')).toBe(URL_A);
    expect(link.target).toBe('_blank');
    expect(link.rel).toBe('noopener noreferrer');
  });

  it.each([
    ['http://127.0.0.1:5200', '127.0.0.1:5200'],
    ['http://localhost', 'localhost:80'],
    ['https://localhost', 'localhost:443'],
    ['http://[::1]:5090', '[::1]:5090'],
  ])('shows on the link where %s leads', (origin, shown) => {
    const link = render(ready(`${origin}/orders/${ORDER}`)).link()!;

    expect(link.textContent?.trim()).toBe(`open (${shown})`);
  });

  it.each([
    'http://localhost.example.org',
    'http://127.0.0.1.example.org',
    'https://dictor.example.org',
    'http://192.168.1.5:5090',
    'http://127.0.0.2:5090',
  ])('says only where to look in a browser for the host of %s', (origin) => {
    const view = render(ready(`${origin}/orders/${ORDER}`));

    expect(view.displays()).toBe(1);
    expect(view.sentence()).toBe(SENTENCE);
  });

  it.each([
    'javascript:alert(1)',
    'data:text/html,x',
    `ftp://127.0.0.1/orders/${ORDER}`,
    `http://user@127.0.0.1:5090/orders/${ORDER}`,
    'http://127.0.0.1:5090/orders/6F1C2A8E-3B4D-4E5F-9A0B-1C2D3E4F5A6B',
    'http://127.0.0.1:5090/settings',
    `${URL_A}?x=1`,
    `${URL_A}#x`,
    `/orders/${ORDER}`,
    null,
  ])('says only where to look for the address %s', (url) => {
    const view = render(ready(url));

    expect(view.displays()).toBe(1);
    expect(view.sentence()).toBe(SENTENCE);
  });

  it('says only where to look in a browser in the server mode', () => {
    serverMode(true);
    const view = render(ready(URL_A));

    expect(view.displays()).toBe(1);
    expect(view.sentence()).toBe(SENTENCE);
  });

  it('says only where to look while the mode is not known', () => {
    session.state.set(null);
    const view = render(ready(URL_A));

    expect(view.displays()).toBe(1);
    expect(view.sentence()).toBe(SENTENCE);
  });

  it.each([false, true])('switches to Dictor inside the client shell, server mode %s, without opening a window', (server) => {
    serverMode(server);
    const open = vi.spyOn(window, 'open');
    const fake = jumps();
    const view = render(ready(`https://dictor.example.org/orders/${ORDER}`), hosted(fake));

    expect(view.displays()).toBe(1);
    view.button()!.click();
    view.update();

    expect(fake.jump).toHaveBeenCalledExactlyOnceWith('write', ORDER);
    expect(open).not.toHaveBeenCalled();
    expect(view.link()).toBeNull();
    expect(view.displays()).toBe(1);
    open.mockRestore();
  });

  it('says only where to look inside a client shell that cannot switch', () => {
    const view = render(ready(URL_A), hosted(jumps(false)));

    expect(view.displays()).toBe(1);
    expect(view.sentence()).toBe(SENTENCE);
  });

  it('says only where to look inside the client shell without an address', () => {
    const view = render(ready(null), hosted(jumps()));

    expect(view.displays()).toBe(1);
    expect(view.sentence()).toBe(SENTENCE);
  });

  it('says where to look after a jump that was not asked', () => {
    const view = render(ready(URL_A), hosted(jumps(true, false)));

    view.button()!.click();
    view.update();

    expect(view.displays()).toBe(1);
    expect(view.sentence()).toBe(SENTENCE);
  });

  it('only says where to look when the end of the call is not known here, also inside the client shell', () => {
    const view = render({ ...answeredRun(RUN_A, 1), drafts: [{ kind: 'LookInDictor', url: null }] }, hosted(jumps()));

    expect(view.displays()).toBe(1);
    expect(view.sentence()).toBe(SENTENCE);
  });

  it('says that Dictor asked back and offers no draft, also inside the client shell', () => {
    const view = render({ ...answeredRun(RUN_A, 1), drafts: [{ kind: 'AskedBack', url: null }] }, hosted(jumps()));

    expect(view.displays()).toBe(1);
    expect(view.sentence()).toBe('ratio.draft.asked-back');
  });

  it('holds the cards when the mode arrives and changes what is shown', () => {
    session.state.set(null);
    const view = render({ ...waitingRun(RUN_A, 1, CARD_A), drafts: [{ kind: 'Ready', url: URL_A }] });
    const hold = vi.spyOn(view.conversation, 'holdCards');

    serverMode(false);
    view.update();

    expect(view.link()).not.toBeNull();
    expect(hold).toHaveBeenCalled();
  });

  it('stands below the cards of its run', () => {
    const { element } = render({ ...waitingRun(RUN_A, 1, CARD_A), drafts: [{ kind: 'Ready', url: URL_A }] });

    const card = element.querySelector('.ratio-confirm-card')!;
    const link = element.querySelector('.ratio-draft-open')!;
    expect(card.compareDocumentPosition(link) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it('counts a note that appears above a card as moving it, one below it not', () => {
    const earlier = answeredRun(RUN_A, 1);
    const waiting = waitingRun(RUN_B, 2, CARD_A);
    const note = [{ kind: 'Ready' as const, url: URL_A }];

    expect(cardsMoved([earlier, waiting], [{ ...earlier, drafts: note }, waiting])).toBe(true);
    expect(cardsMoved([earlier, waiting], [earlier, { ...waiting, drafts: note }])).toBe(false);
  });

  it('counts a note of the card\'s own run that goes away as moving the card', () => {
    const waiting = waitingRun(RUN_A, 1, CARD_A);
    const noted = { ...waiting, drafts: [{ kind: 'Ready' as const, url: URL_A }] };

    expect(cardsMoved([noted], [{ ...waiting, drafts: [] }])).toBe(true);
    expect(cardsMoved([noted], [waiting])).toBe(true);
    expect(cardsMoved([noted], [noted])).toBe(false);
  });
});
