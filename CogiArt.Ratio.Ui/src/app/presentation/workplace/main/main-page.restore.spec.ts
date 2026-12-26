// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { KC_FRAME_OUTSIDE, KcFrameOutside } from '@cogiart/common/frame';
import { ConversationsStore } from '../../../application/conversations/conversations.store';
import { conversationChannelProvider, fakeConversationChannel } from '../../../testing/conversation-channel.testing';
import { beforeInput, inputEvent } from '../../../testing/input-events.testing';
import { composerOf } from '../../../testing/request-composer.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { answeredRun, CURRENT_URL, RUN_A, waitingRun } from '../../../testing/run-fixtures.testing';
import { MainPageComponent } from './main-page.component';

const FRAME: KcFrameOutside = { report: () => undefined, onAction: () => () => undefined, othersUnsaved: () => false, toast: () => undefined, confirm: () => Promise.resolve() };

describe('the main page across reload and hidden window', () => {
  let channel: ReturnType<typeof fakeConversationChannel>;

  beforeEach(() => {
    channel = fakeConversationChannel();
    TestBed.configureTestingModule({
      imports: [MainPageComponent],
      providers: [...ratioTestProviders(), conversationChannelProvider(channel)],
    });
  });

  afterEach(() => {
    const http = TestBed.inject(HttpTestingController);
    http.match('/api/speech/status');
    http.verify();
  });

  function render(restores: boolean) {
    const fixture = TestBed.createComponent(MainPageComponent);
    fixture.componentRef.setInput('restores', restores);
    fixture.detectChanges();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  const http = () => TestBed.inject(HttpTestingController);
  const read = () => http().expectOne((request) => request.url === '/api/runs/' + RUN_A);

  it('shows the current conversation at start', () => {
    const { fixture, element } = render(true);

    http().expectOne(CURRENT_URL).flush({ runIds: [RUN_A] });
    read().flush(waitingRun(RUN_A, 1));
    fixture.detectChanges();

    expect(element.querySelector('.ratio-confirm-approve')).not.toBeNull();
  });

  it('reads it again when the window becomes visible and keeps the unsent text', () => {
    const { fixture, element } = render(true);
    http().expectOne(CURRENT_URL).flush(null, { status: 204, statusText: 'No Content' });
    const field = element.querySelector('#ratio-chat-input') as HTMLTextAreaElement;
    field.dispatchEvent(beforeInput('insertText', 'unsent'));
    field.value = 'unsent';
    field.dispatchEvent(inputEvent('insertText', 'unsent'));

    document.dispatchEvent(new Event('visibilitychange'));
    http().expectOne(CURRENT_URL).flush({ runIds: [RUN_A] });
    read().flush(answeredRun(RUN_A, 1, 'meanwhile'));
    fixture.detectChanges();

    expect(element.textContent).toContain('meanwhile');
    expect(composerOf(fixture).draft()).toBe('unsent');
  });

  it('reads it again inside a frame when the list of the server shows that the bar went on, and only then', () => {
    TestBed.overrideProvider(KC_FRAME_OUTSIDE, { useValue: FRAME });
    const { fixture, element } = render(true);
    http().expectOne(CURRENT_URL).flush(null, { status: 204, statusText: 'No Content' });
    const list = TestBed.inject(ConversationsStore);
    const listed = (runIds: string[]) => {
      list.conversations.set([{ id: 'c1', current: true, status: 'Answered', runIds } as never]);
      list.loaded.set(true);
      fixture.detectChanges();
    };

    listed([]);
    listed([]);
    http().expectNone(CURRENT_URL);

    listed([RUN_A]);
    http().expectOne(CURRENT_URL).flush({ runIds: [RUN_A] });
    read().flush(answeredRun(RUN_A, 1, 'from the bar'));
    fixture.detectChanges();
    expect(element.textContent).toContain('from the bar');
  });

  it('drops the finished runs when the chat panel starts a new conversation', () => {
    const { fixture, element } = render(true);
    http().expectOne(CURRENT_URL).flush({ runIds: [RUN_A] });
    read().flush(answeredRun(RUN_A, 1, 'closed elsewhere'));
    fixture.detectChanges();

    channel.cleared.next();
    fixture.detectChanges();

    expect(element.textContent).not.toContain('closed elsewhere');
  });

  it('asks for nothing where the host does not want it restored', () => {
    render(false);
    document.dispatchEvent(new Event('visibilitychange'));

    http().expectNone(CURRENT_URL);
  });

  it('empties conversation and input when another window signed out', () => {
    const { fixture, element } = render(true);
    http().expectOne(CURRENT_URL).flush({ runIds: [RUN_A] });
    read().flush(answeredRun(RUN_A, 1, 'private answer'));
    const field = element.querySelector('#ratio-chat-input') as HTMLTextAreaElement;
    field.dispatchEvent(beforeInput('insertText', 'unsent'));
    field.value = 'unsent';
    field.dispatchEvent(inputEvent('insertText', 'unsent'));
    fixture.detectChanges();

    channel.signedOut.next();
    fixture.detectChanges();

    expect(element.textContent).not.toContain('private answer');
    expect(field.value).toBe('');
    http().expectOne('/api/session').flush({ state: 'SignedOut' });
  });
});
