// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { registaTestProviders } from '../testing/regista-test-providers.testing';
import { MainPageComponent } from './main-page.component';
import { RunView } from './run-view.interface';

const RUN_ID = '11111111-1111-1111-1111-111111111111';
const PENDING_ID = '22222222-2222-2222-2222-222222222222';

function waitingRun(): RunView {
  return {
    id: RUN_ID,
    status: 'AwaitingConfirmation',
    stopReason: 'None',
    messages: [
      { role: 'Owner', text: 'Draft a letter' },
      { role: 'Assistant', text: '<b>I prepared it</b>' },
    ],
    messageCount: 2,
    pending: [
      {
        id: PENDING_ID,
        connectionName: 'Pennino',
        toolName: 'create_draft',
        title: null,
        arguments: '{\n  "text": "Dear team"\n}',
        expiresUtc: '2026-12-18T12:00:00Z',
      },
    ],
    notices: [{ kind: 'NotConnected', app: 'Distill' }],
  };
}

describe('MainPageComponent', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [MainPageComponent], providers: registaTestProviders() });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function render() {
    const fixture = TestBed.createComponent(MainPageComponent);
    fixture.detectChanges();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  function type(element: HTMLElement, text: string): void {
    const input = element.querySelector('#regista-chat-input') as HTMLTextAreaElement;
    input.value = text;
    input.dispatchEvent(new Event('input'));
  }

  it('shows the empty chat with an enabled input and a disabled send button', () => {
    const { element } = render();

    expect(element.querySelector('#regista-chat-empty')?.textContent).toContain('regista.chat.empty');
    expect((element.querySelector('#regista-chat-input') as HTMLTextAreaElement).disabled).toBe(false);
    expect((element.querySelector('#regista-chat-send') as HTMLButtonElement).disabled).toBe(true);
  });

  it('sends the request and shows the messages, the confirmation card and the notices, model text as plain text', async () => {
    const { fixture, element } = render();
    type(element, 'Draft a letter');
    fixture.detectChanges();
    await fixture.whenStable();
    (element.querySelector('#regista-chat-send') as HTMLButtonElement).click();

    const request = TestBed.inject(HttpTestingController).expectOne('/api/runs');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ message: 'Draft a letter', continueRunId: null });
    request.flush(waitingRun());
    fixture.detectChanges();

    const texts = Array.from(element.querySelectorAll('.regista-message-text')).map((node) => node.textContent);
    expect(texts).toEqual(['Draft a letter', '<b>I prepared it</b>']);
    expect(element.querySelector('.regista-message-text b')).toBeNull();
    expect(element.querySelector('.regista-confirm-app')?.textContent).toContain('Pennino');
    expect(element.querySelector('.regista-confirm-arguments')?.textContent).toContain('Dear team');
    expect(element.querySelector('#regista-notices')?.textContent).toContain('regista.notice.not-connected');
  });

  it('posts the owner click on the card and replaces the run with the answer', async () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();

    (element.querySelector('.regista-confirm-approve') as HTMLButtonElement).click();

    const request = TestBed.inject(HttpTestingController).expectOne(`/api/runs/${RUN_ID}/confirmations/${PENDING_ID}`);
    expect(request.request.body).toEqual({ decision: 'Approve' });
    request.flush({ ...waitingRun(), status: 'Answered', pending: [], messages: [...waitingRun().messages, { role: 'Assistant', text: 'Done' }] });
    fixture.detectChanges();

    expect(element.querySelector('.regista-confirm-card')).toBeNull();
    expect(element.querySelectorAll('.regista-message-text').length).toBe(3);
  });

  it('blocks a new request while a card waits', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.componentInstance.draft.set('Something else');
    fixture.detectChanges();

    expect((element.querySelector('#regista-chat-send') as HTMLButtonElement).disabled).toBe(true);
    expect(element.querySelector('#regista-chat-decide-first')).not.toBeNull();
  });

  it('sends Decline from the decline button and continues the conversation of the last run', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();

    (element.querySelector('.regista-confirm-decline') as HTMLButtonElement).click();
    const controller = TestBed.inject(HttpTestingController);
    controller.expectOne(`/api/runs/${RUN_ID}/confirmations/${PENDING_ID}`).flush({ ...waitingRun(), status: 'Answered', pending: [] });

    fixture.componentInstance.draft.set('And now?');
    fixture.componentInstance.send();
    const next = controller.expectOne('/api/runs');
    expect(next.request.body).toEqual({ message: 'And now?', continueRunId: RUN_ID });
    next.flush({ ...waitingRun(), id: 'other', pending: [] });
  });

  it('drops the cards of a run whose call has expired (404), so the owner can go on', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();

    (element.querySelector('.regista-confirm-approve') as HTMLButtonElement).click();
    TestBed.inject(HttpTestingController)
      .expectOne(`/api/runs/${RUN_ID}/confirmations/${PENDING_ID}`)
      .flush(null, { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();

    expect(element.querySelector('.regista-confirm-card')).toBeNull();
    expect(fixture.componentInstance.waiting()).toBe(false);
    expect(element.querySelector('#regista-chat-error')?.textContent).toContain('regista.error.not-found');
  });

  it('polls a working run every second with its cursor, appends the new messages and stops when it answered', () => {
    vi.useFakeTimers();
    try {
      const { fixture, element } = render();
      fixture.componentInstance.draft.set('Hello');
      fixture.componentInstance.send();
      const controller = TestBed.inject(HttpTestingController);
      controller.expectOne('/api/runs').flush({
        ...waitingRun(),
        status: 'Working',
        pending: [],
        notices: [],
        messages: [{ role: 'Owner', text: 'Hello' }],
        messageCount: 1,
      });
      fixture.detectChanges();
      expect(element.querySelector('#regista-chat-working')).not.toBeNull();
      expect(element.querySelector('#regista-chat-cancel')).not.toBeNull();
      expect(fixture.componentInstance.canSend()).toBe(false);

      vi.advanceTimersByTime(1000);
      const poll = controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`);
      expect(poll.request.params.get('after')).toBe('1');
      poll.flush({ ...waitingRun(), status: 'Answered', pending: [], notices: [], messages: [{ role: 'Assistant', text: 'Hi' }], messageCount: 2 });
      fixture.detectChanges();

      const texts = Array.from(element.querySelectorAll('.regista-message-text')).map((node) => node.textContent);
      expect(texts).toEqual(['Hello', 'Hi']);
      expect(element.querySelector('#regista-chat-working')).toBeNull();
      vi.advanceTimersByTime(3000);
      controller.expectNone((request) => request.url === `/api/runs/${RUN_ID}`);
    } finally {
      vi.useRealTimers();
    }
  });

  it('cancels the working run from the cancel button', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([{ ...waitingRun(), status: 'Working', pending: [] }]);
    fixture.detectChanges();

    (element.querySelector('#regista-chat-cancel') as HTMLButtonElement).click();

    const request = TestBed.inject(HttpTestingController).expectOne(`/api/runs/${RUN_ID}/cancel`);
    expect(request.request.method).toBe('POST');
    request.flush({ ...waitingRun(), status: 'Stopped', stopReason: 'Cancelled', pending: [] });
    fixture.detectChanges();

    expect(element.querySelector('.regista-stop')?.textContent).toContain('regista.stop.cancelled');
    expect(element.querySelector('#regista-chat-cancel')).toBeNull();
  });

  it('disables the card buttons while the run works on a decision', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([{ ...waitingRun(), status: 'Working' }]);
    fixture.detectChanges();

    expect((element.querySelector('.regista-confirm-approve') as HTMLButtonElement).disabled).toBe(true);
    expect((element.querySelector('.regista-confirm-decline') as HTMLButtonElement).disabled).toBe(true);
  });

  it('shows the busy text on a 409', () => {
    const { fixture, element } = render();
    fixture.componentInstance.draft.set('Hello');
    fixture.componentInstance.send();

    TestBed.inject(HttpTestingController).expectOne('/api/runs').flush(null, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();

    expect(element.querySelector('#regista-chat-error')?.textContent).toContain('regista.error.busy');
  });
});
