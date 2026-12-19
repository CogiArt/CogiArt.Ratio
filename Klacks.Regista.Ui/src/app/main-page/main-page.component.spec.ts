// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import { vi } from 'vitest';
import { EMPTY_RUN_MEMORY, MEMORY_POLL_LIMIT } from '../memory/memory.constants';
import { activeItem, CANDIDATE_ID, ITEM_ID, memoryCandidate, memoryItem, memoryOverview } from '../testing/memory-fixtures.testing';
import { registaTestProviders } from '../testing/regista-test-providers.testing';
import { beforeInput, compositionEnd, compositionStart, dropEvent, inputEvent, pasteEvent } from '../testing/input-events.testing';
import { MainPageComponent } from './main-page.component';
import { POLL_RETRIES } from './run.constants';
import { RequestSegment } from './request-segment.interface';
import { RunView } from './run-view.interface';

const RUN_ID = '11111111-1111-1111-1111-111111111111';
const PENDING_ID = '22222222-2222-2222-2222-222222222222';

function waitingRun(): RunView {
  return {
    id: RUN_ID,
    status: 'AwaitingConfirmation',
    stopReason: 'None',
    messages: [
      { role: 'Owner', text: 'Draft a letter', segments: [] },
      { role: 'Assistant', text: '<b>I prepared it</b>', segments: [] },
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
        earlierCallMayHaveRun: false,
      },
    ],
    notices: [{ kind: 'NotConnected', app: 'Distill' }],
    callNotices: [],
    memory: EMPTY_RUN_MEMORY,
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

  function chatInput(element: HTMLElement): HTMLTextAreaElement {
    return element.querySelector('#regista-chat-input') as HTMLTextAreaElement;
  }

  function type(element: HTMLElement, text: string): void {
    const input = chatInput(element);
    input.dispatchEvent(beforeInput('insertText', text));
    input.value = text;
    input.dispatchEvent(inputEvent('insertText', text));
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
    expect(request.request.body).toEqual({ segments: [{ kind: 'Speech', text: 'Draft a letter' }], continueRunId: null });
    request.flush(waitingRun());
    fixture.detectChanges();

    const texts = Array.from(element.querySelectorAll('.regista-message-text')).map((node) => node.textContent);
    expect(texts).toEqual(['Draft a letter', '<b>I prepared it</b>']);
    expect(element.querySelector('.regista-message-text b')).toBeNull();
    expect(element.querySelector('.regista-confirm-app')?.textContent).toContain('Pennino');
    expect(element.querySelector('.regista-confirm-arguments')?.textContent).toContain('Dear team');
    expect(element.querySelector('#regista-notices')?.textContent).toContain('regista.notice.not-connected');
  });

  it('cancels a pending send when the page is destroyed and starts no poll', async () => {
    const { fixture, element } = render();
    type(element, 'Draft a letter');
    fixture.detectChanges();
    await fixture.whenStable();
    (element.querySelector('#regista-chat-send') as HTMLButtonElement).click();
    const controller = TestBed.inject(HttpTestingController);
    const request = controller.expectOne('/api/runs');

    fixture.destroy();

    expect(request.cancelled).toBe(true);
    controller.expectNone((candidate) => candidate.method === 'GET');
  });

  it('cancels a pending decision when the page is destroyed and starts no poll', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();
    (element.querySelector('.regista-confirm-approve') as HTMLButtonElement).click();
    const controller = TestBed.inject(HttpTestingController);
    const request = controller.expectOne(`/api/runs/${RUN_ID}/confirmations/${PENDING_ID}`);

    fixture.destroy();

    expect(request.cancelled).toBe(true);
    controller.expectNone((candidate) => candidate.method === 'GET');
  });

  it('posts the owner click on the card and replaces the run with the answer', async () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();

    (element.querySelector('.regista-confirm-approve') as HTMLButtonElement).click();

    const request = TestBed.inject(HttpTestingController).expectOne(`/api/runs/${RUN_ID}/confirmations/${PENDING_ID}`);
    expect(request.request.body).toEqual({ decision: 'Approve' });
    request.flush({ ...waitingRun(), status: 'Answered', pending: [], messages: [...waitingRun().messages, { role: 'Assistant', text: 'Done', segments: [] }] });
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
    expect(next.request.body).toEqual({ segments: [{ kind: 'Speech', text: 'And now?' }], continueRunId: RUN_ID });
    next.flush({ ...waitingRun(), id: 'other', pending: [] });
  });

  it('leaves a trace of the allowed call where the conversation stood, kept while the run is polled', () => {
    vi.useFakeTimers();
    try {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([waitingRun()]);
      fixture.detectChanges();

      (element.querySelector('.regista-confirm-approve') as HTMLButtonElement).click();
      const controller = TestBed.inject(HttpTestingController);
      controller.expectOne(`/api/runs/${RUN_ID}/confirmations/${PENDING_ID}`).flush({ ...waitingRun(), status: 'Working', pending: [] });
      fixture.detectChanges();

      vi.advanceTimersByTime(1000);
      controller
        .expectOne((request) => request.url === `/api/runs/${RUN_ID}`)
        .flush({ ...waitingRun(), status: 'Answered', pending: [], messages: [{ role: 'Assistant', text: 'Done', segments: [] }], messageCount: 3 });
      fixture.detectChanges();

      const items = Array.from(element.querySelectorAll('.regista-message-text, .regista-decision-trace')).map((node) => node.textContent?.trim());
      expect(items).toEqual(['Draft a letter', '<b>I prepared it</b>', 'regista.decided.approved', 'Done']);
      expect(element.querySelector('.regista-confirm-card')).toBeNull();
    } finally {
      vi.useRealTimers();
    }
  });

  it('leaves a trace of the declined call and forgets it with a new conversation', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();

    (element.querySelector('.regista-confirm-decline') as HTMLButtonElement).click();
    TestBed.inject(HttpTestingController)
      .expectOne(`/api/runs/${RUN_ID}/confirmations/${PENDING_ID}`)
      .flush({ ...waitingRun(), status: 'Answered', pending: [] });
    fixture.detectChanges();

    expect(fixture.componentInstance.decisions()[RUN_ID]).toEqual([{ afterMessage: 2, decision: 'Decline', app: 'Pennino', tool: 'create_draft' }]);
    expect(element.querySelector('.regista-decision-trace')?.textContent).toContain('regista.decided.declined');

    (element.querySelector('#regista-chat-new') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(fixture.componentInstance.decisions()).toEqual({});
    expect(element.querySelector('.regista-decision-trace')).toBeNull();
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
        messages: [{ role: 'Owner', text: 'Hello', segments: [] }],
        messageCount: 1,
      });
      fixture.detectChanges();
      expect(element.querySelector('#regista-chat-working')).not.toBeNull();
      expect(element.querySelector('#regista-chat-cancel')).not.toBeNull();
      expect(fixture.componentInstance.canSend()).toBe(false);

      vi.advanceTimersByTime(1000);
      const poll = controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`);
      expect(poll.request.params.get('after')).toBe('1');
      poll.flush({ ...waitingRun(), status: 'Answered', pending: [], notices: [], messages: [{ role: 'Assistant', text: 'Hi', segments: [] }], messageCount: 2 });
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

  it('shows the notices about writing calls with the app name, kept when the run stopped, and never with a button', async () => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', {
      'regista.call.outcome-unknown': 'may have been carried out, check in {{app}} ({{tool}})',
      'regista.call.new-confirmation-needed': 'not carried out in {{app}}, confirm again',
    });
    await firstValueFrom(translate.use('en'));
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([
      {
        ...waitingRun(),
        status: 'Stopped',
        stopReason: 'Cancelled',
        pending: [],
        callNotices: [
          { kind: 'OutcomeUnknown', app: 'Pennino', tool: 'create_draft' },
          { kind: 'NewConfirmationNeeded', app: 'Pennino', tool: 'create_draft' },
        ],
      },
    ]);
    fixture.detectChanges();

    const notices = Array.from(element.querySelectorAll('.regista-call-notice'));
    expect(notices.map((node) => node.textContent?.trim())).toEqual([
      'may have been carried out, check in Pennino (create_draft)',
      'not carried out in Pennino, confirm again',
    ]);
    expect(notices[0].classList.contains('regista-call-notice-unknown')).toBe(true);
    expect(notices[1].classList.contains('regista-call-notice-unknown')).toBe(false);
    expect(notices.some((node) => node.querySelector('button') !== null)).toBe(false);
    expect(element.querySelector('.regista-confirm-card')).toBeNull();
    expect(element.querySelector('.regista-stop')).not.toBeNull();
  });

  it('keeps Cancel usable while a confirmed call runs and blocks a second decision', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();

    (element.querySelector('.regista-confirm-approve') as HTMLButtonElement).click();
    fixture.detectChanges();
    const controller = TestBed.inject(HttpTestingController);
    const decision = controller.expectOne(`/api/runs/${RUN_ID}/confirmations/${PENDING_ID}`);

    expect((element.querySelector('.regista-confirm-approve') as HTMLButtonElement).disabled).toBe(true);
    expect(element.querySelector('#regista-chat-working')).not.toBeNull();
    const cancel = element.querySelector('#regista-chat-cancel') as HTMLButtonElement;
    expect(cancel.disabled).toBe(false);
    cancel.click();
    controller.expectOne(`/api/runs/${RUN_ID}/cancel`).flush({ ...waitingRun(), status: 'Working' });
    decision.flush({
      ...waitingRun(),
      status: 'Stopped',
      stopReason: 'Cancelled',
      pending: [],
      callNotices: [{ kind: 'OutcomeUnknown', app: 'Pennino', tool: 'create_draft' }],
    });
    fixture.detectChanges();

    expect(element.querySelector('.regista-call-notice')?.textContent).toContain('regista.call.outcome-unknown');
    expect(element.querySelector('.regista-stop')?.textContent).toContain('regista.stop.cancelled');
    expect(element.querySelector('#regista-chat-cancel')).toBeNull();
  });

  it('warns on a card whose tool had an earlier call with an unknown outcome', () => {
    const { fixture, element } = render();
    const run = waitingRun();
    fixture.componentInstance.runs.set([{ ...run, pending: [{ ...run.pending[0], earlierCallMayHaveRun: true }] }]);
    fixture.detectChanges();

    expect(element.querySelector('.regista-confirm-warning')?.textContent).toContain('regista.confirm.earlier-may-have-run');
  });

  it('shows the notices as hints whose button opens the settings section that fixes them', () => {
    const { fixture, element } = render();
    const opened: string[] = [];
    fixture.componentInstance.openSettings.subscribe((section) => opened.push(section));
    fixture.componentInstance.runs.set([
      { ...waitingRun(), notices: [{ kind: 'NotConnected', app: 'Distill' }, { kind: 'NoModel', app: '' }] },
    ]);
    fixture.detectChanges();

    const links = Array.from(element.querySelectorAll('.regista-notice-link')) as HTMLButtonElement[];
    expect(links.map((link) => link.textContent?.trim())).toEqual(['regista.notice.open-mcp-client', 'regista.notice.open-ai']);
    links.forEach((link) => link.click());
    expect(opened).toEqual(['mcp-client', 'ai']);
  });

  it('shows the working indicator while a run works and names the confirmed call while a decision is on its way', () => {
    const { fixture, element } = render();
    expect(element.querySelector('#regista-chat-working')).toBeNull();

    fixture.componentInstance.runs.set([{ ...waitingRun(), status: 'Working', pending: [] }]);
    fixture.detectChanges();
    expect(element.querySelector('#regista-chat-working')?.textContent).toContain('regista.chat.working');
    expect(element.querySelector('#regista-chat-working .spinner-border')).not.toBeNull();

    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();
    expect(element.querySelector('#regista-chat-working')).toBeNull();
    (element.querySelector('.regista-confirm-approve') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(element.querySelector('#regista-chat-working')?.textContent).toContain('regista.chat.working-confirmed');
    TestBed.inject(HttpTestingController)
      .expectOne(`/api/runs/${RUN_ID}/confirmations/${PENDING_ID}`)
      .flush({ ...waitingRun(), status: 'Answered', pending: [] });
  });

  it('marks the owner and Regista messages differently', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();

    const messages = Array.from(element.querySelectorAll('.regista-message'));
    expect(messages[0].classList.contains('regista-message-owner')).toBe(true);
    expect(messages[1].classList.contains('regista-message-assistant')).toBe(true);
  });

  it('shows the exact stored arguments, character for character', () => {
    const { fixture, element } = render();
    const run = waitingRun();
    const exact = '{"text":"Dear  team\\n","amount":1.50,"tag":"<b>x</b>"}';
    fixture.componentInstance.runs.set([{ ...run, pending: [{ ...run.pending[0], arguments: exact }] }]);
    fixture.detectChanges();

    const block = element.querySelector('.regista-confirm-arguments');
    expect(block?.textContent).toBe(exact);
    expect(block?.querySelector('b')).toBeNull();
  });

  it('names the tool once when the display name is missing or equals the raw name', () => {
    const { fixture, element } = render();
    const run = waitingRun();
    fixture.componentInstance.runs.set([{ ...run, pending: [{ ...run.pending[0], title: 'create_draft' }] }]);
    fixture.detectChanges();

    expect(element.querySelector('.regista-confirm-tool')?.textContent?.trim()).toBe('create_draft');
  });

  it('shows the display name and the raw name when they differ', () => {
    const { fixture, element } = render();
    const run = waitingRun();
    fixture.componentInstance.runs.set([{ ...run, pending: [{ ...run.pending[0], title: 'Create a draft' }] }]);
    fixture.detectChanges();

    const tool = element.querySelector('.regista-confirm-tool');
    expect(tool?.textContent).toContain('Create a draft');
    expect(tool?.querySelector('.regista-confirm-tool-raw')?.textContent).toBe('create_draft');
  });

  it('shows no warning on a card without an earlier unknown outcome', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();

    expect(element.querySelector('.regista-confirm-warning')).toBeNull();
  });

  it('reads the run again when a decision request fails, so a notice from the server is not missed', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();

    (element.querySelector('.regista-confirm-approve') as HTMLButtonElement).click();
    const controller = TestBed.inject(HttpTestingController);
    controller
      .expectOne(`/api/runs/${RUN_ID}/confirmations/${PENDING_ID}`)
      .flush(null, { status: 502, statusText: 'Bad Gateway' });
    const read = controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`);
    expect(read.request.params.get('after')).toBe('0');
    read.flush({
      ...waitingRun(),
      status: 'Answered',
      pending: [],
      callNotices: [{ kind: 'OutcomeUnknown', app: 'Pennino', tool: 'create_draft' }],
    });
    fixture.detectChanges();

    expect(element.querySelector('.regista-confirm-card')).toBeNull();
    expect(element.querySelector('.regista-call-notice')?.textContent).toContain('regista.call.outcome-unknown');
    expect(element.querySelector('#regista-chat-error')?.textContent).toContain('regista.error.failed');
    expect(element.querySelector('.regista-decision-trace')).toBeNull();
  });

  describe('composer', () => {
    async function renderWithBlocks(segments: RequestSegment[]) {
      const translate = TestBed.inject(TranslateService);
      translate.setTranslation('en', {
        'regista.chat.segment-remove-pasted': 'Remove pasted text {{n}}',
        'regista.chat.segment-remove-speech': 'Remove written text {{n}}',
      });
      await firstValueFrom(translate.use('en'));
      const { fixture, element } = render();
      fixture.componentInstance.segments.set(segments);
      fixture.detectChanges();
      return { element };
    }

    it('names each block in the aria-label of its remove button by kind and its number among the blocks of that kind', async () => {
      const { element } = await renderWithBlocks([
        { kind: 'Speech', text: 'Summarise this: ' },
        { kind: 'Pasted', text: 'First figures' },
        { kind: 'Speech', text: 'and ' },
        { kind: 'Pasted', text: 'Second figures' },
      ]);

      const labels = Array.from(element.querySelectorAll('.regista-chat-segment-remove')).map((button) => button.getAttribute('aria-label'));
      expect(labels).toEqual(['Remove written text 1', 'Remove pasted text 1', 'Remove written text 2', 'Remove pasted text 2']);
    });

    it('ties the textarea to the block list with aria-describedby only while the list exists', async () => {
      const { element } = await renderWithBlocks([]);
      expect(chatInput(element).hasAttribute('aria-describedby')).toBe(false);
      expect(element.querySelector('#regista-chat-segments')).toBeNull();

      const withBlocks = await renderWithBlocks([{ kind: 'Pasted', text: 'Figures' }]);
      const describedBy = chatInput(withBlocks.element).getAttribute('aria-describedby');
      expect(describedBy).toBe('regista-chat-segments');
      expect(withBlocks.element.querySelector(`#${describedBy}`)).not.toBeNull();
    });

    it('turns pasted text into a marked block and sends the segments in order', () => {
      const { fixture, element } = render();
      type(element, 'Summarise this: ');
      const input = chatInput(element);
      input.setSelectionRange(input.value.length, input.value.length);
      const paste = pasteEvent('Quarterly figures');
      input.dispatchEvent(paste);
      fixture.detectChanges();

      expect(paste.defaultPrevented).toBe(true);
      expect(input.value).toBe('');
      expect(element.querySelector('.regista-chat-segment-pasted .regista-chat-segment-text')?.textContent).toBe('Quarterly figures');
      expect(element.querySelector('.regista-chat-segment-pasted .regista-chat-segment-label')?.textContent).toContain('regista.chat.pasted-label');
      expect(element.querySelector('.regista-chat-segment-pasted textarea, .regista-chat-segment-pasted input, .regista-chat-segment-pasted [contenteditable]')).toBeNull();

      type(element, 'Thanks');
      fixture.detectChanges();
      (element.querySelector('#regista-chat-send') as HTMLButtonElement).click();
      const request = TestBed.inject(HttpTestingController).expectOne('/api/runs');
      expect(request.request.body).toEqual({
        segments: [
          { kind: 'Speech', text: 'Summarise this: ' },
          { kind: 'Pasted', text: 'Quarterly figures' },
          { kind: 'Speech', text: 'Thanks' },
        ],
        continueRunId: null,
      });
      request.flush({ ...waitingRun(), pending: [] });
      fixture.detectChanges();
      expect(element.querySelector('#regista-chat-segments')).toBeNull();
    });

    it('keeps the text after the caret in the input when pasting in the middle', () => {
      const { fixture, element } = render();
      type(element, 'Before after');
      const input = chatInput(element);
      input.setSelectionRange(7, 7);
      input.dispatchEvent(pasteEvent('PASTE'));
      fixture.detectChanges();

      expect(fixture.componentInstance.segments()).toEqual([
        { kind: 'Speech', text: 'Before ' },
        { kind: 'Pasted', text: 'PASTE' },
      ]);
      expect(fixture.componentInstance.draft()).toBe('after');
    });

    it.each([
      ['a drop', dropEvent],
      ['a paste', pasteEvent],
    ])('keeps the marked text when %s lands on a selection: the block goes to the selection start', (_name, make) => {
      const { fixture, element } = render();
      type(element, 'Before MARKED after');
      const input = chatInput(element);
      input.setSelectionRange(7, 13);
      const event = make('BLOCK');
      input.dispatchEvent(event);
      fixture.detectChanges();

      expect(event.defaultPrevented).toBe(true);
      expect(fixture.componentInstance.segments()).toEqual([
        { kind: 'Speech', text: 'Before ' },
        { kind: 'Pasted', text: 'BLOCK' },
      ]);
      expect(fixture.componentInstance.draft()).toBe('MARKED after');
      expect(input.value).toBe('MARKED after');
    });

    it.each([
      ['spaces', '   '],
      ['line breaks', '\n\n'],
      ['mixed whitespace', ' \t\n '],
    ])('creates no block when only %s are inserted: nothing changes', (_name, text) => {
      const { fixture, element } = render();
      type(element, 'My words here');
      const input = chatInput(element);
      input.setSelectionRange(3, 8);
      const segmentsBefore = fixture.componentInstance.segments();
      for (const event of [pasteEvent(text), dropEvent(text)]) {
        input.dispatchEvent(event);
        expect(event.defaultPrevented).toBe(true);
      }
      fixture.detectChanges();

      expect(fixture.componentInstance.segments()).toBe(segmentsBefore);
      expect(fixture.componentInstance.draft()).toBe('My words here');
      expect(input.value).toBe('My words here');
      expect(input.selectionStart).toBe(3);
      expect(input.selectionEnd).toBe(8);
    });

    it('turns dropped text into a pasted block', () => {
      const { fixture, element } = render();
      const drop = dropEvent('Dragged text');
      chatInput(element).dispatchEvent(drop);
      fixture.detectChanges();

      expect(drop.defaultPrevented).toBe(true);
      expect(fixture.componentInstance.segments()).toEqual([{ kind: 'Pasted', text: 'Dragged text' }]);
    });

    it('turns an input type outside the allow-list into a pasted block', () => {
      const { fixture, element } = render();
      const replacement = beforeInput('insertReplacementText', 'the');
      chatInput(element).dispatchEvent(replacement);
      fixture.detectChanges();

      expect(replacement.defaultPrevented).toBe(true);
      expect(fixture.componentInstance.segments()).toEqual([{ kind: 'Pasted', text: 'the' }]);
    });

    it('counts text from an input method editor (Safari composition events) as typed', () => {
      const { fixture, element } = render();
      const input = chatInput(element);
      const events = ['insertFromComposition', 'deleteCompositionText', 'deleteByComposition', 'insertCompositionText'].map((inputType) =>
        beforeInput(inputType, null),
      );
      for (const event of events) {
        input.dispatchEvent(event);
      }

      input.value = '日本語';
      input.dispatchEvent(inputEvent('insertFromComposition', '日本語'));
      fixture.detectChanges();

      expect(events.map((event) => event.defaultPrevented)).toEqual([false, false, false, false]);
      expect(fixture.componentInstance.segments()).toEqual([]);
      expect(fixture.componentInstance.draft()).toBe('日本語');
    });

    describe('composition (Chrome and Gboard deliver the whole composition text in every step)', () => {
      function compose(input: HTMLTextAreaElement, before: string, after: string, steps: string[]): void {
        input.dispatchEvent(compositionStart());
        for (const data of steps) {
          typeOn(input, 'insertCompositionText', before + data + after, data);
        }
        input.dispatchEvent(compositionEnd(steps[steps.length - 1]));
      }

      it('counts a multi-step composition (k, ka, the final kana) as speech with no block', () => {
        const { fixture, element } = render();
        const input = chatInput(element);
        compose(input, '', '', ['k', 'ka', 'か']);
        fixture.detectChanges();

        expect(fixture.componentInstance.segments()).toEqual([]);
        expect(fixture.componentInstance.draft()).toBe('か');
        expect(input.value).toBe('か');
      });

      it('counts a composition in the middle of the draft as speech', () => {
        const { fixture, element } = render();
        const input = chatInput(element);
        typeOn(input, 'insertText', 'Hello world', 'Hello world');
        input.setSelectionRange(6, 6);
        compose(input, 'Hello ', 'world', ['k', 'ka', 'か']);
        fixture.detectChanges();

        expect(fixture.componentInstance.segments()).toEqual([]);
        expect(fixture.componentInstance.draft()).toBe('Hello かworld');
      });

      it('counts a composition that replaces a selection as speech', () => {
        const { fixture, element } = render();
        const input = chatInput(element);
        typeOn(input, 'insertText', 'Hello world', 'Hello world');
        input.setSelectionRange(0, 5);
        compose(input, '', ' world', ['k', 'か']);

        expect(fixture.componentInstance.segments()).toEqual([]);
        expect(fixture.componentInstance.draft()).toBe('か world');
      });

      it('turns foreign text added in a composition step into a pasted block and keeps the owner words as speech', () => {
        const { fixture, element } = render();
        const input = chatInput(element);
        input.dispatchEvent(compositionStart());
        typeOn(input, 'insertCompositionText', 'k', 'k');
        typeOn(input, 'insertCompositionText', 'kaFOREIGN', 'ka');
        fixture.detectChanges();

        expect(fixture.componentInstance.segments()).toEqual([
          { kind: 'Speech', text: 'ka' },
          { kind: 'Pasted', text: 'FOREIGN' },
        ]);
        expect(fixture.componentInstance.draft()).toBe('');
        expect(input.value).toBe('');
      });

      it('applies the normal rules again after compositionend', () => {
        const { fixture, element } = render();
        const input = chatInput(element);
        compose(input, '', '', ['k', 'か']);
        typeOn(input, 'insertText', 'かx', 'x');

        expect(fixture.componentInstance.segments()).toEqual([]);
        expect(fixture.componentInstance.draft()).toBe('かx');

        typeOn(input, 'insertText', 'かxSNEAK', 'y');
        expect(fixture.componentInstance.segments()).toEqual([
          { kind: 'Speech', text: 'かx' },
          { kind: 'Pasted', text: 'SNEAK' },
        ]);
      });

      it('counts several consecutive compositions (dictation) as speech', () => {
        const { fixture, element } = render();
        const input = chatInput(element);
        let text = '';
        for (const phrase of ['hello', 'hello there', 'hello there friend']) {
          input.dispatchEvent(compositionStart());
          typeOn(input, 'insertCompositionText', text + phrase.slice(0, 2), phrase.slice(0, 2));
          typeOn(input, 'insertCompositionText', text + phrase, phrase);
          input.dispatchEvent(compositionEnd(phrase));
          text += phrase;
        }
        fixture.detectChanges();

        expect(fixture.componentInstance.segments()).toEqual([]);
        expect(fixture.componentInstance.draft()).toBe('hellohello therehello there friend');
      });

      it('keeps a Safari-style final insertFromComposition after compositionend as speech', () => {
        const { fixture, element } = render();
        const input = chatInput(element);
        input.dispatchEvent(compositionStart());
        typeOn(input, 'insertCompositionText', 'か', 'か');
        input.dispatchEvent(compositionEnd('か'));
        typeOn(input, 'insertFromComposition', 'か', 'か');

        expect(fixture.componentInstance.segments()).toEqual([]);
        expect(fixture.componentInstance.draft()).toBe('か');
      });
    });

    it.each([
      ['historyUndo', 3, 8],
      ['historyRedo', 3, 8],
      ['insertTranspose', 3, 8],
      ['historyUndo', 5, 5],
      ['historyRedo', 5, 5],
      ['insertTranspose', 5, 5],
    ])('does nothing but cancel for %s with no text (selection %i-%i): no block, no cut, no deletion', (inputType, start, end) => {
      const { fixture, element } = render();
      type(element, 'My words here');
      const input = chatInput(element);
      input.setSelectionRange(start, end);
      const segmentsBefore = fixture.componentInstance.segments();
      const history = beforeInput(inputType);
      input.dispatchEvent(history);
      fixture.detectChanges();

      expect(history.defaultPrevented).toBe(true);
      expect(fixture.componentInstance.segments()).toBe(segmentsBefore);
      expect(fixture.componentInstance.segments()).toEqual([]);
      expect(fixture.componentInstance.draft()).toBe('My words here');
      expect(input.value).toBe('My words here');
      expect(input.selectionStart).toBe(start);
      expect(input.selectionEnd).toBe(end);
    });

    it('does nothing but cancel for a drop without text: the draft and the selection stay', () => {
      const { fixture, element } = render();
      type(element, 'My words here');
      const input = chatInput(element);
      input.setSelectionRange(3, 8);
      const drop = dropEvent('');
      input.dispatchEvent(drop);
      fixture.detectChanges();

      expect(drop.defaultPrevented).toBe(true);
      expect(fixture.componentInstance.segments()).toEqual([]);
      expect(fixture.componentInstance.draft()).toBe('My words here');
      expect(input.value).toBe('My words here');
      expect(input.selectionStart).toBe(3);
      expect(input.selectionEnd).toBe(8);
    });

    it('fails closed: text that arrives without a typed beforeinput becomes a pasted block', () => {
      const { fixture, element } = render();
      type(element, 'My words ');
      const input = chatInput(element);
      input.value = 'My words Autofilled';
      input.dispatchEvent(new Event('input'));
      fixture.detectChanges();

      expect(fixture.componentInstance.segments()).toEqual([
        { kind: 'Speech', text: 'My words ' },
        { kind: 'Pasted', text: 'Autofilled' },
      ]);
      expect(fixture.componentInstance.draft()).toBe('');
    });

    it('fails closed after a typed beforeinput that brought no input: the next untyped input is a pasted block', () => {
      const { fixture, element } = render();
      const input = chatInput(element);
      input.dispatchEvent(beforeInput('deleteContentBackward'));
      input.value = 'Autofilled';
      input.dispatchEvent(new Event('input'));
      fixture.detectChanges();

      expect(fixture.componentInstance.segments()).toEqual([{ kind: 'Pasted', text: 'Autofilled' }]);
      expect(fixture.componentInstance.draft()).toBe('');
    });

    function typeOn(input: HTMLTextAreaElement, inputType: string, value: string, data: string | null, beforeData: string | null = data): void {
      input.dispatchEvent(beforeInput(inputType, beforeData));
      input.value = value;
      input.dispatchEvent(inputEvent(inputType, data));
    }

    it('keeps normal typing as speech, one character after another', () => {
      const { fixture, element } = render();
      const input = chatInput(element);
      typeOn(input, 'insertText', 'a', 'a');
      typeOn(input, 'insertText', 'ab', 'b');

      expect(fixture.componentInstance.segments()).toEqual([]);
      expect(fixture.componentInstance.draft()).toBe('ab');
    });

    it('turns text that changed the value without an input event into a pasted block, never speech', () => {
      const { fixture, element } = render();
      const input = chatInput(element);
      typeOn(input, 'insertText', 'a', 'a');
      typeOn(input, 'insertText', 'ab', 'b');
      input.value = 'abFOREIGN';
      typeOn(input, 'insertText', 'abFOREIGNc', 'c');

      const segments = fixture.componentInstance.segments();
      expect(segments).toEqual([
        { kind: 'Speech', text: 'ab' },
        { kind: 'Pasted', text: 'FOREIGNc' },
      ]);
      expect(segments.filter((segment) => segment.kind === 'Speech').some((segment) => segment.text.includes('FOREIGN'))).toBe(false);
      expect(fixture.componentInstance.draft()).toBe('');
      expect(input.value).toBe('');
    });

    it('turns an insertText whose inserted part differs from the event data into a pasted block', () => {
      const { fixture, element } = render();
      const input = chatInput(element);
      typeOn(input, 'insertText', 'Hello', 'H');

      expect(fixture.componentInstance.segments()).toEqual([{ kind: 'Pasted', text: 'Hello' }]);
      expect(fixture.componentInstance.draft()).toBe('');
    });

    it('turns an insertText without event data into a pasted block', () => {
      const { fixture, element } = render();
      typeOn(chatInput(element), 'insertText', 'x', null, 'x');

      expect(fixture.componentInstance.segments()).toEqual([{ kind: 'Pasted', text: 'x' }]);
    });

    it.each(['insertLineBreak', 'insertParagraph'])('counts exactly a line break from %s as speech', (inputType) => {
      const { fixture, element } = render();
      const input = chatInput(element);
      typeOn(input, 'insertText', 'a', 'a');
      typeOn(input, inputType, 'a\n', null);

      expect(fixture.componentInstance.segments()).toEqual([]);
      expect(fixture.componentInstance.draft()).toBe('a\n');
    });

    it.each(['insertLineBreak', 'insertParagraph'])('turns other text arriving with %s into a pasted block', (inputType) => {
      const { fixture, element } = render();
      const input = chatInput(element);
      typeOn(input, 'insertText', 'a', 'a');
      typeOn(input, inputType, 'a\nSECRET', null);

      expect(fixture.componentInstance.segments()).toEqual([
        { kind: 'Speech', text: 'a' },
        { kind: 'Pasted', text: '\nSECRET' },
      ]);
      expect(fixture.componentInstance.draft()).toBe('');
    });

    it('counts a pure deletion as speech', () => {
      const { fixture, element } = render();
      const input = chatInput(element);
      typeOn(input, 'insertText', 'abc', 'abc');
      typeOn(input, 'deleteContentBackward', 'ab', null);

      expect(fixture.componentInstance.segments()).toEqual([]);
      expect(fixture.componentInstance.draft()).toBe('ab');
    });

    it('turns a deletion that comes with an insertion into a pasted block', () => {
      const { fixture, element } = render();
      const input = chatInput(element);
      typeOn(input, 'insertText', 'abc', 'abc');
      typeOn(input, 'deleteContentBackward', 'abFOREIGN', null);

      expect(fixture.componentInstance.segments()).toEqual([
        { kind: 'Speech', text: 'ab' },
        { kind: 'Pasted', text: 'FOREIGN' },
      ]);
      expect(fixture.componentInstance.draft()).toBe('');
    });

    it.each(['insertCompositionText', 'insertFromComposition'])('counts %s with matching data as speech', (inputType) => {
      const { fixture, element } = render();
      typeOn(chatInput(element), inputType, 'こん', 'こん');

      expect(fixture.componentInstance.segments()).toEqual([]);
      expect(fixture.componentInstance.draft()).toBe('こん');
    });

    it.each(['insertCompositionText', 'insertFromComposition'])('turns %s with non-matching data into a pasted block', (inputType) => {
      const { fixture, element } = render();
      typeOn(chatInput(element), inputType, 'こん', 'x');

      expect(fixture.componentInstance.segments()).toEqual([{ kind: 'Pasted', text: 'こん' }]);
      expect(fixture.componentInstance.draft()).toBe('');
    });

    it('resets the typed flag after a rejected change: a following normal keystroke is speech again', () => {
      const { fixture, element } = render();
      const input = chatInput(element);
      typeOn(input, 'insertText', 'Hello', 'H');
      typeOn(input, 'insertText', 'x', 'x');

      expect(fixture.componentInstance.segments()).toEqual([{ kind: 'Pasted', text: 'Hello' }]);
      expect(fixture.componentInstance.draft()).toBe('x');
      input.value = 'xy';
      input.dispatchEvent(new Event('input'));
      expect(fixture.componentInstance.segments()).toEqual([
        { kind: 'Pasted', text: 'Hello' },
        { kind: 'Speech', text: 'x' },
        { kind: 'Pasted', text: 'y' },
      ]);
    });

    it('removes a block with its button and sends only pasted text when nothing was typed', () => {
      const { fixture, element } = render();
      chatInput(element).dispatchEvent(pasteEvent('First'));
      chatInput(element).dispatchEvent(pasteEvent('Second'));
      fixture.detectChanges();

      (element.querySelector('.regista-chat-segment-remove') as HTMLButtonElement).click();
      fixture.detectChanges();
      expect(fixture.componentInstance.segments()).toEqual([{ kind: 'Pasted', text: 'Second' }]);
      expect((element.querySelector('#regista-chat-send') as HTMLButtonElement).disabled).toBe(false);
    });

    it('marks the pasted segments of an owner message in the conversation', () => {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([
        {
          ...waitingRun(),
          pending: [],
          messages: [
            {
              role: 'Owner',
              text: 'Look\n\nPASTED',
              segments: [
                { kind: 'Speech', text: 'Look' },
                { kind: 'Pasted', text: 'PASTED' },
              ],
            },
          ],
        },
      ]);
      fixture.detectChanges();

      expect(element.querySelector('.regista-message-pasted .regista-message-text')?.textContent).toBe('PASTED');
      expect(Array.from(element.querySelectorAll('.regista-message-text')).map((node) => node.textContent)).toEqual(['Look', 'PASTED']);
    });
  });

  describe('memory under a run', () => {
    function answeredRun(memory: Partial<RunView['memory']>): RunView {
      return { ...waitingRun(), status: 'Answered', pending: [], notices: [], memory: { ...EMPTY_RUN_MEMORY, ...memory } };
    }

    it('polls the memory part of an answered run and shows the offered candidate with the original sentence', () => {
      vi.useFakeTimers();
      try {
        const { fixture, element } = render();
        fixture.componentInstance.draft.set('Antworte immer kurz.');
        fixture.componentInstance.send();
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne('/api/runs').flush(answeredRun({ state: 'Pending' }));
        fixture.detectChanges();
        expect(element.querySelector('.regista-run-memory-pending')?.textContent).toContain('regista.memory.pending');

        vi.advanceTimersByTime(1000);
        controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`).flush(answeredRun({ state: 'Done', offered: [memoryCandidate()] }));
        fixture.detectChanges();

        expect(element.querySelector('.regista-run-memory-pending')).toBeNull();
        expect(element.querySelector('regista-memory-candidate-card .regista-memory-text')?.textContent).toContain('Keep answers short.');
        expect(element.querySelector('regista-memory-candidate-card .regista-memory-original')?.textContent).toContain('Antworte immer kurz.');
        vi.advanceTimersByTime(3000);
        controller.expectNone((request) => request.url === `/api/runs/${RUN_ID}`);
      } finally {
        vi.useRealTimers();
      }
    });

    it('stops polling the memory after the poll limit and says the check is late', () => {
      vi.useFakeTimers();
      try {
        const { fixture, element } = render();
        fixture.componentInstance.draft.set('Hallo');
        fixture.componentInstance.send();
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne('/api/runs').flush(answeredRun({ state: 'Pending' }));

        for (let poll = 0; poll < MEMORY_POLL_LIMIT; poll++) {
          vi.advanceTimersByTime(1000);
          controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`).flush(answeredRun({ state: 'Pending' }));
        }

        vi.advanceTimersByTime(5000);
        controller.expectNone((request) => request.url === `/api/runs/${RUN_ID}`);
        fixture.detectChanges();
        expect(element.querySelector('.regista-run-memory-pending')).toBeNull();
        expect(element.querySelector('.regista-run-memory-notice')?.textContent).toContain('regista.memory.pending-late');
      } finally {
        vi.useRealTimers();
      }
    });

    it.each([
      ['an expired run (404)', { status: 404, statusText: 'Not Found' }],
      ['a network error', { status: 0, statusText: 'Unknown Error' }],
    ])('says the check is late and stops polling when the memory read keeps failing with %s', (_label, failure) => {
      vi.useFakeTimers();
      try {
        const { fixture, element } = render();
        fixture.componentInstance.draft.set('Hallo');
        fixture.componentInstance.send();
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne('/api/runs').flush(answeredRun({ state: 'Pending' }));

        vi.advanceTimersByTime(1000);
        for (let attempt = 0; attempt < POLL_RETRIES; attempt++) {
          controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`).flush(null, failure);
          fixture.detectChanges();
          expect(element.querySelector('.regista-run-memory-pending')).not.toBeNull();
          vi.advanceTimersByTime(2000);
        }

        controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`).flush(null, failure);
        fixture.detectChanges();

        expect(element.querySelector('.regista-run-memory-pending')).toBeNull();
        expect(element.querySelector('.regista-run-memory-notice')?.textContent).toContain('regista.memory.pending-late');
        vi.advanceTimersByTime(5000);
        controller.expectNone((request) => request.url === `/api/runs/${RUN_ID}`);
      } finally {
        vi.useRealTimers();
      }
    });

    it('keeps polling the memory after one failed read and shows the result of the retry', () => {
      vi.useFakeTimers();
      try {
        const { fixture, element } = render();
        fixture.componentInstance.draft.set('Hallo');
        fixture.componentInstance.send();
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne('/api/runs').flush(answeredRun({ state: 'Pending' }));

        vi.advanceTimersByTime(1000);
        controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`).flush(null, { status: 0, statusText: 'Unknown Error' });
        fixture.detectChanges();
        expect(element.querySelector('.regista-run-memory-pending')).not.toBeNull();

        vi.advanceTimersByTime(2000);
        controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`).flush(answeredRun({ state: 'Done', offered: [memoryCandidate()] }));
        fixture.detectChanges();

        expect(element.querySelector('.regista-run-memory-pending')).toBeNull();
        expect(element.querySelector('.regista-run-memory-notice')).toBeNull();
        expect(element.querySelector('regista-memory-candidate-card .regista-memory-text')?.textContent).toContain('Keep answers short.');
      } finally {
        vi.useRealTimers();
      }
    });

    it('drops an offered candidate once the owner kept it', () => {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([answeredRun({ state: 'Done', offered: [memoryCandidate()] })]);
      fixture.detectChanges();

      (element.querySelector('.regista-memory-accept') as HTMLButtonElement).click();
      TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush(memoryOverview([memoryItem()]));
      fixture.detectChanges();

      expect(element.querySelector('regista-memory-candidate-card')).toBeNull();
    });

    it('drops the offered candidate that lapsed because the replaced item changed meanwhile', () => {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([answeredRun({ state: 'Done', offered: [memoryCandidate({ replacesItemId: ITEM_ID, replacesText: 'Old text.' })] })]);
      fixture.detectChanges();

      (element.querySelector('.regista-memory-accept') as HTMLButtonElement).click();
      const controller = TestBed.inject(HttpTestingController);
      controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush({ code: 'ReplacedItemChanged' }, { status: 409, statusText: 'Conflict' });
      controller
        .expectOne('/api/memory')
        .flush(memoryOverview([memoryItem({ text: 'Edited text.' })], [], [memoryCandidate({ replacesItemId: ITEM_ID, replacesText: 'Edited text.', status: 'Expired' })]));
      fixture.detectChanges();

      expect(element.querySelector('regista-memory-candidate-card')).toBeNull();
    });

    describe('the lapse notice of a change card', () => {
      const SECOND_CANDIDATE_ID = '55555555-5555-5555-5555-555555555555';
      const LAPSE_NOTICE = '.regista-run-memory-lapsed';

      function lapseFirstCard(): ReturnType<typeof render> {
        const rendered = render();
        rendered.fixture.componentInstance.runs.set([
          answeredRun({
            state: 'Done',
            offered: [memoryCandidate({ replacesItemId: ITEM_ID, replacesText: 'Old text.' }), memoryCandidate({ id: SECOND_CANDIDATE_ID, proposedText: 'Second.' })],
          }),
        ]);
        rendered.fixture.detectChanges();
        (rendered.element.querySelector('.regista-memory-accept') as HTMLButtonElement).click();
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush({ code: 'ReplacedItemChanged' }, { status: 409, statusText: 'Conflict' });
        controller
          .expectOne('/api/memory')
          .flush(memoryOverview([memoryItem({ text: 'Edited text.' })], [memoryCandidate({ id: SECOND_CANDIDATE_ID, proposedText: 'Second.' })], [memoryCandidate({ status: 'Expired' })]));
        rendered.fixture.detectChanges();
        return rendered;
      }

      it('stays under the run after the card vanished', () => {
        const { element } = lapseFirstCard();

        expect(element.querySelectorAll('regista-memory-candidate-card').length).toBe(1);
        const notice = element.querySelector(LAPSE_NOTICE) as HTMLElement;
        expect(notice.textContent).toContain('regista.memory.error.replaced-changed');
        expect(notice.getAttribute('role')).toBe('status');
        expect(notice.getAttribute('aria-live')).toBe('polite');
      });

      it('survives the return of the main page and its re-read', () => {
        const { fixture, element } = lapseFirstCard();

        fixture.componentRef.setInput('visible', false);
        fixture.detectChanges();
        fixture.componentRef.setInput('visible', true);
        fixture.detectChanges();
        TestBed.inject(HttpTestingController)
          .expectOne((request) => request.url === `/api/runs/${RUN_ID}`)
          .flush(answeredRun({ state: 'Done', offered: [memoryCandidate({ id: SECOND_CANDIDATE_ID, proposedText: 'Second.' })] }));
        fixture.detectChanges();

        expect(element.querySelector(LAPSE_NOTICE)).not.toBeNull();
      });

      it('goes when the owner acts on another card of the run', () => {
        const { fixture, element } = lapseFirstCard();

        (element.querySelector('.regista-memory-accept') as HTMLButtonElement).click();
        fixture.detectChanges();

        TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${SECOND_CANDIDATE_ID}/decision`);
        expect(element.querySelector(LAPSE_NOTICE)).toBeNull();
      });

      it('goes when a new run starts', () => {
        const { fixture, element } = lapseFirstCard();

        fixture.componentInstance.draft.set('Next');
        fixture.componentInstance.send();
        TestBed.inject(HttpTestingController)
          .expectOne('/api/runs')
          .flush({ ...answeredRun({ state: 'Done' }), id: 'second-run' });
        fixture.detectChanges();

        expect(element.querySelector(LAPSE_NOTICE)).toBeNull();
      });

      it('goes when the run is cancelled', () => {
        const { fixture, element } = lapseFirstCard();
        fixture.componentInstance.runs.update((runs) => runs.map((run) => ({ ...run, status: 'Working' })));
        fixture.detectChanges();

        fixture.componentInstance.cancel();
        TestBed.inject(HttpTestingController).expectOne(`/api/runs/${RUN_ID}/cancel`).flush(answeredRun({ state: 'Done' }));
        fixture.detectChanges();

        expect(element.querySelector(LAPSE_NOTICE)).toBeNull();
      });

      it.each(['NotAllowed', 'Duplicate'])('is not created by a %s refusal', (code) => {
        const { fixture, element } = render();
        fixture.componentInstance.runs.set([answeredRun({ state: 'Done', offered: [memoryCandidate()] })]);
        fixture.detectChanges();

        (element.querySelector('.regista-memory-accept') as HTMLButtonElement).click();
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush({ code }, { status: 409, statusText: 'Conflict' });
        controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`).flush(answeredRun({ state: 'Done', offered: [memoryCandidate()] }));
        fixture.detectChanges();

        expect(element.querySelector(LAPSE_NOTICE)).toBeNull();
        expect(element.querySelector('regista-memory-candidate-card .regista-memory-error')).not.toBeNull();
      });
    });

    describe('when the main page returns', () => {
      function backToMain(fixture: ReturnType<typeof render>['fixture']): void {
        fixture.componentRef.setInput('visible', false);
        fixture.detectChanges();
        fixture.componentRef.setInput('visible', true);
        fixture.detectChanges();
      }

      function runReads(): (request: { url: string }) => boolean {
        return (request) => request.url === `/api/runs/${RUN_ID}`;
      }

      it('reads the memory part of a run with cards once and replaces the card list with the fresh one', () => {
        const { fixture, element } = render();
        fixture.componentInstance.runs.set([answeredRun({ state: 'Done', offered: [memoryCandidate()] })]);
        fixture.detectChanges();
        expect(element.querySelectorAll('regista-memory-candidate-card').length).toBe(1);

        backToMain(fixture);
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne(runReads()).flush(answeredRun({ state: 'Done', offered: [] }));
        fixture.detectChanges();

        expect(element.querySelector('regista-memory-candidate-card')).toBeNull();
        expect(fixture.componentInstance.runs()[0].messages.length).toBe(2);

        backToMain(fixture);
        controller.expectNone(runReads());
      });

      it('reads the memory part of a run with a stored item', () => {
        const { fixture } = render();
        fixture.componentInstance.runs.set([answeredRun({ state: 'Done', stored: [memoryItem()] })]);
        fixture.detectChanges();

        backToMain(fixture);
        TestBed.inject(HttpTestingController).expectOne(runReads()).flush(answeredRun({ state: 'Done', stored: [] }));
        fixture.detectChanges();

        expect(fixture.componentInstance.runs()[0].memory.stored).toEqual([]);
      });

      it('reads nothing for a run without cards or items, and nothing when the page was never hidden', () => {
        const { fixture } = render();
        fixture.componentInstance.runs.set([answeredRun({ state: 'Done' })]);
        fixture.detectChanges();

        backToMain(fixture);
        fixture.componentRef.setInput('visible', true);
        fixture.detectChanges();

        TestBed.inject(HttpTestingController).expectNone(runReads());
      });

      it('leaves a working run to its own poll and starts no polling of its own', () => {
        vi.useFakeTimers();
        try {
          const { fixture } = render();
          fixture.componentInstance.runs.set([{ ...answeredRun({ state: 'Done', offered: [memoryCandidate()] }), status: 'Working' }]);
          fixture.detectChanges();

          backToMain(fixture);
          const controller = TestBed.inject(HttpTestingController);
          controller.expectNone(runReads());

          fixture.componentInstance.runs.set([answeredRun({ state: 'Done', offered: [memoryCandidate()] })]);
          backToMain(fixture);
          controller.expectOne(runReads()).flush(answeredRun({ state: 'Done', offered: [memoryCandidate()] }));
          vi.advanceTimersByTime(5000);
          controller.expectNone(runReads());
        } finally {
          vi.useRealTimers();
        }
      });

      it.each(['NotAllowed', 'MemoryFull', 'Duplicate'])('reads the memory part of the run again after a %s refusal and keeps the error text', (code) => {
        const { fixture, element } = render();
        fixture.componentInstance.runs.set([answeredRun({ state: 'Done', offered: [memoryCandidate()] })]);
        fixture.detectChanges();

        (element.querySelector('.regista-memory-accept') as HTMLButtonElement).click();
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush({ code }, { status: 409, statusText: 'Conflict' });
        controller.expectOne(runReads()).flush(answeredRun({ state: 'Done', offered: [memoryCandidate()], capReached: true }));
        fixture.detectChanges();

        expect(element.querySelector('regista-memory-candidate-card .regista-memory-error')).not.toBeNull();
        expect(element.querySelector('.regista-run-memory-notice')?.textContent).toContain('regista.memory.cap-reached');
        controller.expectNone(runReads());
      });

      it('drops the card after a refusal when the fresh memory part no longer offers it', () => {
        const { fixture, element } = render();
        fixture.componentInstance.runs.set([answeredRun({ state: 'Done', offered: [memoryCandidate()] })]);
        fixture.detectChanges();

        (element.querySelector('.regista-memory-accept') as HTMLButtonElement).click();
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush({ code: 'NotAllowed' }, { status: 409, statusText: 'Conflict' });
        controller.expectOne(runReads()).flush(answeredRun({ state: 'Done', offered: [] }));
        fixture.detectChanges();

        expect(element.querySelector('regista-memory-candidate-card')).toBeNull();
      });

      it('reads the run only after a 409, not after another failure', () => {
        const { fixture, element } = render();
        fixture.componentInstance.runs.set([answeredRun({ state: 'Done', offered: [memoryCandidate()] })]);
        fixture.detectChanges();

        (element.querySelector('.regista-memory-accept') as HTMLButtonElement).click();
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush(null, { status: 500, statusText: 'Server Error' });

        controller.expectNone(runReads());
      });
    });

    it('shows a directly stored item with Undo, the active items of the run and the notices', () => {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([
        answeredRun({ state: 'NotNoted', stored: [memoryItem()], activeItems: [activeItem()], capReached: true }),
        { ...answeredRun({ state: 'Unavailable' }), id: 'second' },
      ]);
      fixture.detectChanges();

      expect(element.querySelector('regista-memory-item-card .regista-memory-withdraw')?.textContent).toContain('regista.memory.undo');
      expect(element.querySelector('.regista-run-memory-active summary')?.textContent).toContain('regista.memory.active-in-run');
      expect(element.querySelector('.regista-run-memory-active li .regista-memory-text')?.textContent).toContain('Keep answers short.');
      expect(element.querySelector('.regista-run-memory-active li .regista-memory-original')?.textContent).toContain('Antworte immer kurz.');
      expect(element.querySelector('.regista-run-memory-active li .regista-memory-original-label')?.textContent).toContain('regista.memory.original');
      const notices = Array.from(element.querySelectorAll('.regista-run-memory-notice')).map((node) => node.textContent?.trim());
      expect(notices).toEqual(['regista.memory.not-noted', 'regista.memory.cap-reached', 'regista.memory.unavailable']);
      expect(element.querySelector('.regista-run-memory-contradiction')).toBeNull();
    });

    it('shows the kind before each known item and the matched keywords after a selected item', () => {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([
        answeredRun({
          state: 'Done',
          activeItems: [
            activeItem(),
            activeItem({ id: 'b', text: 'Project Atlas is due at the end of March.', originQuote: 'Projekt Atlas muss Ende März fertig sein.', kind: 'Project', matchedKeywords: ['Atlas', 'Ende März'] }),
          ],
        }),
      ]);
      fixture.detectChanges();

      const rows = Array.from(element.querySelectorAll('.regista-run-memory-active li'));
      expect(rows.length).toBe(2);
      expect(rows[0].querySelector('.regista-memory-kind')?.textContent).toContain('regista.memory.kind.preference');
      expect(rows[0].querySelector('.regista-memory-hint')).toBeNull();
      expect(rows[1].querySelector('.regista-memory-kind')?.textContent).toContain('regista.memory.kind.project');
      expect(rows[1].querySelector('.regista-memory-hint')?.textContent).toContain('regista.memory.keywords.matched');
      expect(rows[1].querySelector('.regista-memory-hint')?.textContent).toContain('Atlas, Ende März');
      const order = Array.from(rows[1].children).map((child) => child.className.split(' ')[0]);
      expect(order.indexOf('regista-memory-kind')).toBeLessThan(order.indexOf('regista-memory-text'));
      expect(order.indexOf('regista-memory-hint')).toBeGreaterThan(order.indexOf('regista-memory-text'));
    });

    it('says when more projects and decisions matched than fit and when pasted text named known ones, each as a status notice', () => {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([answeredRun({ state: 'Done', selectionCapped: true, pastedKeywordsSkipped: true })]);
      fixture.detectChanges();

      const notices = Array.from(element.querySelectorAll('.regista-run-memory-notice'));
      expect(notices.map((node) => node.textContent?.trim())).toEqual(['regista.memory.selection-capped', 'regista.memory.pasted-keywords-skipped']);
      expect(notices.map((node) => node.getAttribute('role'))).toEqual(['status', 'status']);

      fixture.componentInstance.runs.set([answeredRun({ state: 'Done' })]);
      fixture.detectChanges();
      expect(element.querySelectorAll('.regista-run-memory-notice').length).toBe(0);
    });

    it('keeps the stored item with Undo and says the rest of the conversation could not be checked', () => {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([answeredRun({ state: 'Done', stored: [memoryItem()], incomplete: true })]);
      fixture.detectChanges();

      expect(element.querySelector('regista-memory-item-card .regista-memory-withdraw')?.textContent).toContain('regista.memory.undo');
      const notices = Array.from(element.querySelectorAll('.regista-run-memory-notice')).map((node) => node.textContent?.trim());
      expect(notices).toEqual(['regista.memory.incomplete']);
    });

    it('says that a command could not be noted next to what was noted, and says nothing without the flag', () => {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([answeredRun({ state: 'Done', stored: [memoryItem()], commandDiscarded: true })]);
      fixture.detectChanges();

      const notices = () => Array.from(element.querySelectorAll('.regista-run-memory-notice')).map((node) => node.textContent?.trim());
      expect(notices()).toEqual(['regista.memory.command-discarded']);

      fixture.componentInstance.runs.set([answeredRun({ state: 'Done', stored: [memoryItem()] })]);
      fixture.detectChanges();

      expect(notices()).toEqual([]);
    });

    it('names the old item a directly stored item may contradict and points to the Memory page', () => {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([
        answeredRun({
          state: 'Done',
          stored: [memoryItem()],
          mayContradict: [{ storedItemId: ITEM_ID, oldItemId: 'old', oldText: 'Address customers informally.' }],
        }),
      ]);
      fixture.detectChanges();

      const notice = element.querySelector('.regista-run-memory-contradiction') as HTMLElement;
      expect(notice.textContent).toContain('regista.memory.may-contradict');
      expect(notice.textContent).toContain('Address customers informally.');
      expect(notice.textContent).toContain('regista.memory.may-contradict-hint');
    });
  });
});
