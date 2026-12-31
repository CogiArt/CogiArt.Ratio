// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Provider } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { SessionStateService } from '@cogiart/common/auth';
import { KcShellRoleNames } from '@cogiart/common/core';
import { KcItemJumpService } from '@cogiart/common/frame';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { cardsMoved } from '../../../application/runs/card-positions.helper';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { RunView } from '../../../domain/models/runs/run-view.interface';
import { FakeSessionState, sessionState } from '../../../testing/fake-session-state.testing';
import { answeredRun, CARD_A, RUN_A, RUN_B, waitingRun } from '../../../testing/run-fixtures.testing';
import { hostedShellHost } from '../../../testing/shell-host.testing';
import { ConversationLogComponent } from './conversation-log.component';

const NOTE = '6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b';
const URL_A = `http://127.0.0.1:5080/notes/${NOTE}`;
const SHOWN = '.ratio-note-title, .ratio-note-jump, .ratio-note-open';

const noted = (url: string): RunView => ({ ...answeredRun(RUN_A, 1), readNotes: [{ url }] });

describe('the note of Auditus a run read', () => {
  let session: FakeSessionState;
  let history: ReturnType<typeof vi.spyOn>;

  const jumps = () => ({ offered: vi.fn(() => true), jump: vi.fn(() => true) });
  const hosted = (fake: ReturnType<typeof jumps>): Provider[] => [hostedShellHost(), { provide: KcItemJumpService, useValue: fake }];
  const frame = (chat: boolean) => ({
    chat: chat ? { open: vi.fn(), close: vi.fn() } : undefined,
    othersUnsaved: vi.fn(() => false),
    toast: vi.fn(),
  });

  beforeEach(() => {
    session = new FakeSessionState();
    session.state.set({ ...sessionState('SignedIn'), serverMode: false });
    history = vi.spyOn(window.history, 'pushState').mockImplementation(() => undefined);
  });

  afterEach(() => history.mockRestore());

  function render(run: RunView, providers: Provider[] = []) {
    TestBed.configureTestingModule({
      imports: [ConversationLogComponent, TranslateModule.forRoot()],
      providers: [provideHttpClient(), provideHttpClientTesting(), RunConversationService, { provide: SessionStateService, useValue: session }, ...providers],
    });
    const fixture = TestBed.createComponent(ConversationLogComponent);
    TestBed.inject(RunConversationService).append(run);
    TestBed.tick();
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    return {
      shown: () => element.querySelectorAll(SHOWN).length,
      button: () => element.querySelector<HTMLButtonElement>('.ratio-note-jump'),
      link: () => element.querySelector<HTMLAnchorElement>('.ratio-note-open'),
    };
  }

  it('links the note in a browser in the local mode', () => {
    const view = render(noted(URL_A));

    expect(view.link()?.getAttribute('href')).toBe(URL_A);
    expect(view.link()?.rel).toBe('noopener noreferrer');
    expect(view.button()).toBeNull();
  });

  it.each([
    'javascript:alert(1)',
    `http://user@127.0.0.1:5080/notes/${NOTE}`,
    `http://127.0.0.1:5080/orders/${NOTE}`,
    `${URL_A}?x=1`,
    `http://127.0.0.1:5080/notes/${NOTE.toUpperCase()}`,
    `http://example.org/notes/${NOTE}`,
  ])('shows nothing in a browser for the address %s', (url) => {
    expect(render(noted(url)).shown()).toBe(0);
  });

  it('asks the client shell for the note under the role that listens', () => {
    const fake = jumps();
    const view = render(noted(URL_A), hosted(fake));

    view.button()!.click();

    expect(fake.jump).toHaveBeenCalledWith(KcShellRoleNames.LISTEN, NOTE);
  });

  it('moves the surrounding page to the note', () => {
    const view = render(noted(URL_A), [{ provide: KC_FRAME_OUTSIDE, useValue: frame(false) }]);

    view.button()!.click();

    expect(history).toHaveBeenCalledWith(null, '', `/auditus/notes/${NOTE}`);
  });

  it('stays and says so while another app of that page holds unsaved input', () => {
    const outside = frame(false);
    outside.othersUnsaved.mockReturnValue(true);
    const view = render(noted(URL_A), [{ provide: KC_FRAME_OUTSIDE, useValue: outside }]);

    view.button()!.click();

    expect(history).not.toHaveBeenCalled();
    expect(outside.toast).toHaveBeenCalledOnce();
  });

  it('asks from the chat window of the surrounding page for the note', () => {
    const outside = frame(true);
    const view = render(noted(URL_A), [{ provide: KC_FRAME_OUTSIDE, useValue: outside }]);

    view.button()!.click();

    expect(outside.chat!.open).toHaveBeenCalledExactlyOnceWith('note', NOTE);
    expect(history).not.toHaveBeenCalled();
  });

  it('counts a new note as something that can move a waiting card', () => {
    const earlier = answeredRun(RUN_B, 1);
    const waiting = waitingRun(RUN_A, 1, CARD_A);

    expect(cardsMoved([earlier, waiting], [{ ...earlier, readNotes: [{ url: URL_A }] }, waiting])).toBe(true);
  });
});
