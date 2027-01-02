// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { fakeConversationChannel } from '../../../testing/conversation-channel.testing';
import { HttpTestingController } from '@angular/common/http/testing';
import { readFileSync } from 'fs';
import { dirname, join } from 'path';
import { fileURLToPath } from 'url';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { KcBarComponent, KcBarFieldDirective, KcBarOrigin } from '@cogiart/common/bar';
import { SpeechSettingsRevisionService } from '@cogiart/common/speech';
import { TranslateService } from '@ngx-translate/core';
import { firstValueFrom, Subject } from 'rxjs';
import { vi } from 'vitest';
import { EMPTY_RUN_MEMORY, MEMORY_POLL_LIMIT } from '../../../domain/constants/memory.constants';
import { fakeArgumentsLayout } from '../../../testing/arguments-layout.testing';
import { activeItem, CANDIDATE_ID, ITEM_ID, memoryCandidate, memoryItem, memoryOverview } from '../../../testing/memory-fixtures.testing';
import { composerOf } from '../../../testing/request-composer.testing';
import { expectWithdraw } from '../../../testing/expect-withdraw.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { beforeInput, inputEvent, pasteEvent } from '../../../testing/input-events.testing';
import { MainPageComponent } from './main-page.component';
import { ConversationChannelService } from '../../../application/panel/conversation-channel.service';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { ConversationBroadcastChannel } from '../../../infrastructure/broadcast/conversation-broadcast.channel';
import { SIGNED_OUT_MESSAGE } from '../../../domain/constants/panel.constants';
import { POLL_RETRIES } from '../../../domain/constants/run.constants';
import { RequestSegment } from '../../../domain/models/runs/request-segment.interface';
import { RunView } from '../../../domain/models/runs/run-view.interface';

const RUN_ID = '11111111-1111-1111-1111-111111111111';
const PENDING_ID = '22222222-2222-2222-2222-222222222222';
const SEND_BUTTON = '.kc-bar-send';
const SPEECH_STATUS_URL = '/api/speech/status';
const SPEECH_VOICE_URL = '/api/speech/voice';
const UNREACHABLE_STATUS = { engine: 'Local', ready: false, reason: 'Unreachable', chosenModel: null };
const READY_STATUS = { engine: 'Local', ready: true, reason: null, chosenModel: 'Ready' };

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
        connectionName: 'Dictor',
        toolName: 'create_draft',
        title: null,
        arguments: '{\n  "text": "Dear team"\n}',
        expiresUtc: '2026-12-18T12:00:00Z',
        earlierCallMayHaveRun: false,
      },
    ],
    notices: [{ kind: 'NotConnected', app: 'Auditus' }],
    callNotices: [],
    memory: EMPTY_RUN_MEMORY,
  };
}

describe('MainPageComponent', () => {
  let restoreLayout: () => void;

  beforeEach(() => {
    restoreLayout = fakeArgumentsLayout();
    TestBed.configureTestingModule({ imports: [MainPageComponent], providers: ratioTestProviders() });
  });

  afterEach(() => {
    restoreLayout();
    const http = TestBed.inject(HttpTestingController);
    http.match(SPEECH_STATUS_URL);
    http.match(SPEECH_VOICE_URL);
    http.verify();
  });

  function render() {
    const fixture = TestBed.createComponent(MainPageComponent);
    fixture.detectChanges();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  function chatInput(element: HTMLElement): HTMLTextAreaElement {
    return element.querySelector('#ratio-chat-input') as HTMLTextAreaElement;
  }

  function type(element: HTMLElement, text: string): void {
    const input = chatInput(element);
    input.dispatchEvent(beforeInput('insertText', text));
    input.value = text;
    input.dispatchEvent(inputEvent('insertText', text));
  }

  function sendTyped(fixture: ReturnType<typeof render>['fixture'], text: string): void {
    const element = fixture.nativeElement as HTMLElement;
    type(element, text);
    fixture.detectChanges();
    (element.querySelector(SEND_BUTTON) as HTMLButtonElement).click();
  }

  describe('uniform bar look', () => {
    const stylesheet = readFileSync(join(dirname(fileURLToPath(import.meta.url)), '../../shared/request-composer/request-composer.component.scss'), 'utf8');

    it('starts the field as one line in the multiline frame and lets it grow', () => {
      const { element } = render();
      const field = chatInput(element);

      expect(field.getAttribute('rows')).toBe('1');
      expect(element.querySelector('.kc-bar-row')?.classList.contains('kc-bar-row-multiline')).toBe(true);
      type(element, 'Hello');
      expect(field.style.getPropertyValue('resize')).toBe('none');
    });

    it('has no resize handle in its stylesheet', () => {
      expect(stylesheet).not.toMatch(/resize:\s*(vertical|both|horizontal)/);
      expect(stylesheet).toMatch(/\.ratio-chat-input\s*\{[^}]*resize:\s*none/);
    });

    it('keeps the new-conversation control out of the bar row and inside the conversation view', () => {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([waitingRun()]);
      fixture.detectChanges();
      const control = element.querySelector('#ratio-chat-new') as HTMLButtonElement;

      expect(control).not.toBeNull();
      expect(control.closest('kc-bar')).toBeNull();
      expect(control.closest('.kc-bar-row')).toBeNull();
      expect(control.closest('#ratio-conversation')).not.toBeNull();
      expect(control.closest('[role="log"]')).toBeNull();
    });

    it('shows the role icon of the conduct role, which Common draws in the full role colour', () => {
      const { element } = render();
      const icon = element.querySelector('.kc-bar-role-icon kc-icon-brain') as HTMLElement;

      expect(icon.classList.contains('kc-icon-conduct')).toBe(true);
    });
  });

  describe('what it tells the chat window', () => {
    const accepted = async (framed: boolean): Promise<unknown[][]> => {
      const channel = fakeConversationChannel();
      TestBed.overrideProvider(ConversationChannelService, { useValue: channel });
      if (framed) {
        const outside = { bar: () => undefined, onAction: () => () => undefined, report: () => undefined, othersUnsaved: () => false };
        TestBed.overrideProvider(KC_FRAME_OUTSIDE, { useValue: outside });
      }
      const { fixture } = render();
      type(fixture.nativeElement as HTMLElement, 'Draft a letter');
      fixture.detectChanges();
      await fixture.whenStable();
      (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>(SEND_BUTTON)!.click();
      TestBed.inject(HttpTestingController).expectOne('/api/runs').flush(waitingRun());
      TestBed.inject(HttpTestingController).match(() => true);
      return channel.announceAccepted.mock.calls;
    };

    it('names an accepted run where a frame draws the bar, so its chat window reads it from the server', async () => {
      expect(await accepted(true)).toEqual([[waitingRun().id, null]]);
    });

    it('names nothing without such a frame', async () => {
      expect(await accepted(false)).toEqual([]);
    });
  });

  it('shows the empty chat with an enabled input and a disabled send button', () => {
    const { element } = render();

    expect(element.querySelector('#ratio-chat-empty')?.textContent).toContain('ratio.chat.empty');
    expect((element.querySelector('#ratio-chat-input') as HTMLTextAreaElement).disabled).toBe(false);
    expect((element.querySelector(SEND_BUTTON) as HTMLButtonElement).disabled).toBe(true);
  });

  it('sends the request and shows the messages, the confirmation card and the notices, model text as plain text', async () => {
    const { fixture, element } = render();
    type(element, 'Draft a letter');
    fixture.detectChanges();
    await fixture.whenStable();
    (element.querySelector(SEND_BUTTON) as HTMLButtonElement).click();

    const request = TestBed.inject(HttpTestingController).expectOne('/api/runs');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ segments: [{ kind: 'Speech', text: 'Draft a letter' }], continueRunId: null, pageReach: 'Own' });
    request.flush(waitingRun());
    fixture.detectChanges();

    const texts = Array.from(element.querySelectorAll('.ratio-message-text')).map((node) => node.textContent);
    expect(texts).toEqual(['Draft a letter', '<b>I prepared it</b>']);
    expect(element.querySelector('.ratio-message-text b')).toBeNull();
    expect(element.querySelector('.ratio-confirm-app')?.textContent).toContain('Dictor');
    expect(element.querySelector('.ratio-confirm-arguments')?.textContent).toContain('Dear team');
    expect(element.querySelector('#ratio-notices')?.textContent).toContain('ratio.notice.not-connected');
  });

  it('stops a running dictation on a sign-out elsewhere, so no recording puts text back', () => {
    const messages = new Subject<unknown>();
    TestBed.overrideProvider(ConversationBroadcastChannel, { useValue: { messages, post: () => undefined } });
    const { fixture } = render();
    const cancel = vi.spyOn(composerOf(fixture).speech, 'cancel');

    messages.next({ type: SIGNED_OUT_MESSAGE });

    TestBed.inject(HttpTestingController).match(() => true);
    expect(cancel).toHaveBeenCalled();
  });

  it('cancels a pending send when the page is destroyed and starts no poll', async () => {
    const { fixture, element } = render();
    type(element, 'Draft a letter');
    fixture.detectChanges();
    await fixture.whenStable();
    (element.querySelector(SEND_BUTTON) as HTMLButtonElement).click();
    const controller = TestBed.inject(HttpTestingController);
    const request = controller.expectOne('/api/runs');

    fixture.destroy();

    expect(request.cancelled).toBe(true);
    controller.expectNone((candidate) => candidate.method === 'GET' && candidate.url !== SPEECH_STATUS_URL);
  });

  it('cancels a pending decision when the page is destroyed and starts no poll', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();
    TestBed.tick();
    (element.querySelector('.ratio-confirm-approve') as HTMLButtonElement).click();
    const controller = TestBed.inject(HttpTestingController);
    const request = controller.expectOne(`/api/runs/${RUN_ID}/confirmations/${PENDING_ID}`);

    fixture.destroy();

    expect(request.cancelled).toBe(true);
    controller.expectNone((candidate) => candidate.method === 'GET' && candidate.url !== SPEECH_STATUS_URL);
  });

  it('posts the owner click on the card and replaces the run with the answer', async () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();

    TestBed.tick();
    (element.querySelector('.ratio-confirm-approve') as HTMLButtonElement).click();

    const request = TestBed.inject(HttpTestingController).expectOne(`/api/runs/${RUN_ID}/confirmations/${PENDING_ID}`);
    expect(request.request.body).toEqual({ decision: 'Approve' });
    request.flush({ ...waitingRun(), status: 'Answered', pending: [], messages: [...waitingRun().messages, { role: 'Assistant', text: 'Done', segments: [] }] });
    fixture.detectChanges();

    expect(element.querySelector('.ratio-confirm-card')).toBeNull();
    expect(element.querySelectorAll('.ratio-message-text').length).toBe(3);
  });

  it('blocks a new request while a card waits', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    composerOf(fixture).draft.set('Something else');
    fixture.detectChanges();

    expect(composerOf(fixture).canSend()).toBe(false);
    expect(element.querySelector(SEND_BUTTON)).toBeNull();
    expect(element.querySelector('#ratio-chat-decide-first')).not.toBeNull();
  });

  it('does nothing on Enter while a card waits', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    type(element, 'Something else');
    fixture.detectChanges();

    chatInput(element).dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));

    TestBed.inject(HttpTestingController).expectNone('/api/runs');
    expect(composerOf(fixture).draft()).toBe('Something else');
  });

  it('sends Decline from the decline button and continues the conversation of the last run', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();

    (element.querySelector('.ratio-confirm-decline') as HTMLButtonElement).click();
    const controller = TestBed.inject(HttpTestingController);
    controller.expectOne(`/api/runs/${RUN_ID}/confirmations/${PENDING_ID}`).flush({ ...waitingRun(), status: 'Answered', pending: [] });

    sendTyped(fixture, 'And now?');
    const next = controller.expectOne('/api/runs');
    expect(next.request.body).toEqual({ segments: [{ kind: 'Speech', text: 'And now?' }], continueRunId: RUN_ID, pageReach: 'Own' });
    next.flush({ ...waitingRun(), id: 'other', pending: [] });
  });

  it('leaves a trace of the allowed call where the conversation stood, kept while the run is polled', () => {
    vi.useFakeTimers();
    try {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([waitingRun()]);
      fixture.detectChanges();

      TestBed.tick();
      (element.querySelector('.ratio-confirm-approve') as HTMLButtonElement).click();
      const controller = TestBed.inject(HttpTestingController);
      controller.expectOne(`/api/runs/${RUN_ID}/confirmations/${PENDING_ID}`).flush({ ...waitingRun(), status: 'Working', pending: [] });
      fixture.detectChanges();

      vi.advanceTimersByTime(1000);
      controller
        .expectOne((request) => request.url === `/api/runs/${RUN_ID}`)
        .flush({ ...waitingRun(), status: 'Answered', pending: [], messages: [{ role: 'Assistant', text: 'Done', segments: [] }], messageCount: 3 });
      fixture.detectChanges();

      const items = Array.from(element.querySelectorAll('.ratio-message-text, .ratio-decision-trace')).map((node) => node.textContent?.trim());
      expect(items).toEqual(['Draft a letter', '<b>I prepared it</b>', 'ratio.decided.approved', 'Done']);
      expect(element.querySelector('.ratio-confirm-card')).toBeNull();
    } finally {
      vi.useRealTimers();
    }
  });

  it('leaves a trace of the declined call and forgets it with a new conversation', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();

    (element.querySelector('.ratio-confirm-decline') as HTMLButtonElement).click();
    TestBed.inject(HttpTestingController)
      .expectOne(`/api/runs/${RUN_ID}/confirmations/${PENDING_ID}`)
      .flush({ ...waitingRun(), status: 'Answered', pending: [] });
    fixture.detectChanges();

    expect(fixture.componentInstance.decisions()[RUN_ID]).toEqual([{ afterMessage: 2, decision: 'Decline', app: 'Dictor', tool: 'create_draft' }]);
    expect(element.querySelector('.ratio-decision-trace')?.textContent).toContain('ratio.decided.declined');

    (element.querySelector('#ratio-chat-new') as HTMLButtonElement).click();
    const close = TestBed.inject(HttpTestingController).expectOne('/api/runs/current/close');
    expect(close.request.body).toEqual({ runIds: [RUN_ID] });
    close.flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();

    expect(fixture.componentInstance.decisions()).toEqual({});
    expect(element.querySelector('.ratio-decision-trace')).toBeNull();
  });

  it('asks before a new conversation discards a waiting confirmation', async () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();
    const controller = TestBed.inject(HttpTestingController);
    const press = async (selector: string): Promise<void> => {
      (document.querySelector(selector) as HTMLButtonElement).click();
      fixture.detectChanges();
      await new Promise((resolve) => setTimeout(resolve));
    };

    await press('#ratio-chat-new');
    expect(document.querySelector('ngb-modal-window')?.textContent).toContain('ratio.chat.new-discard.message');
    await press('ngb-modal-window .cancel-btn');
    controller.expectNone('/api/runs/current/close');
    expect(element.querySelector('.ratio-confirm-card')).not.toBeNull();

    await press('#ratio-chat-new');
    await press('ngb-modal-window .btn-danger');
    controller.expectOne('/api/runs/current/close').flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();
    expect(element.querySelector('.ratio-confirm-card')).toBeNull();
  });

  it('drops the cards of a run whose call has expired (404), so the owner can go on', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();

    TestBed.tick();
    (element.querySelector('.ratio-confirm-approve') as HTMLButtonElement).click();
    TestBed.inject(HttpTestingController)
      .expectOne(`/api/runs/${RUN_ID}/confirmations/${PENDING_ID}`)
      .flush(null, { status: 404, statusText: 'Not Found' });
    TestBed.inject(HttpTestingController)
      .expectOne((request) => request.url === `/api/runs/${RUN_ID}`)
      .flush(null, { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();

    expect(element.querySelector('.ratio-confirm-card')).toBeNull();
    expect(fixture.componentInstance.waiting()).toBe(false);
    expect(element.querySelector('#ratio-chat-error')?.textContent).toContain('ratio.error.not-found');
  });

  it('polls a working run every second with its cursor, appends the new messages and stops when it answered', () => {
    vi.useFakeTimers();
    try {
      const { fixture, element } = render();
      sendTyped(fixture, 'Hello');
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
      expect(element.querySelector('#ratio-chat-working')).not.toBeNull();
      expect(element.querySelector('.kc-bar-stop')).not.toBeNull();
      expect(composerOf(fixture).canSend()).toBe(false);

      vi.advanceTimersByTime(1000);
      const poll = controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`);
      expect(poll.request.params.get('after')).toBe('1');
      poll.flush({ ...waitingRun(), status: 'Answered', pending: [], notices: [], messages: [{ role: 'Assistant', text: 'Hi', segments: [] }], messageCount: 2 });
      fixture.detectChanges();

      const texts = Array.from(element.querySelectorAll('.ratio-message-text')).map((node) => node.textContent);
      expect(texts).toEqual(['Hello', 'Hi']);
      expect(element.querySelector('#ratio-chat-working')).toBeNull();
      vi.advanceTimersByTime(3000);
      controller.expectNone((request) => request.url === `/api/runs/${RUN_ID}`);
    } finally {
      vi.useRealTimers();
    }
  });

  it('shows grip and fold but no conversation control and no second cancel button, only the frame stop while a run works', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([{ ...waitingRun(), status: 'Working', pending: [] }]);
    fixture.detectChanges();

    expect(element.querySelector('.kc-bar-grip')).not.toBeNull();
    expect(element.querySelector<HTMLButtonElement>('.kc-bar-fold')?.disabled).toBe(true);
    expect(element.querySelector('.kc-bar-conversation')).toBeNull();
    expect(element.querySelectorAll('.kc-bar-stop').length).toBe(1);
    expect(element.querySelector('#ratio-chat-new')).not.toBeNull();
    expect(Array.from(element.querySelectorAll('button')).some((button) => button.id === 'ratio-chat-cancel')).toBe(false);
  });

  it('keeps the frame stop reachable while a run only waits for a decision', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();

    expect(element.querySelector('.kc-bar-stop')).not.toBeNull();
  });

  it('cancels the working run from the cancel button', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([{ ...waitingRun(), status: 'Working', pending: [] }]);
    fixture.detectChanges();

    (element.querySelector('.kc-bar-stop') as HTMLButtonElement).click();

    const request = TestBed.inject(HttpTestingController).expectOne(`/api/runs/${RUN_ID}/cancel`);
    expect(request.request.method).toBe('POST');
    request.flush({ ...waitingRun(), status: 'Stopped', stopReason: 'Cancelled', pending: [] });
    fixture.detectChanges();

    expect(element.querySelector('.ratio-stop')?.textContent).toContain('ratio.stop.cancelled');
    expect(element.querySelector('.kc-bar-stop')).toBeNull();
  });

  it('disables the card buttons while the run works on a decision', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([{ ...waitingRun(), status: 'Working' }]);
    fixture.detectChanges();

    expect((element.querySelector('.ratio-confirm-approve') as HTMLButtonElement).disabled).toBe(true);
    expect((element.querySelector('.ratio-confirm-decline') as HTMLButtonElement).disabled).toBe(true);
  });

  it('keeps the request and shows the waiting card when a card refuses it', () => {
    const waitingId = RUN_ID;
    const { fixture, element } = render();
    const http = TestBed.inject(HttpTestingController);
    sendTyped(fixture, 'Keep me');
    http
      .expectOne('/api/runs')
      .flush({ code: 'ConfirmationWaiting', waitingRunId: waitingId }, { status: 409, statusText: 'Conflict' });
    http.expectOne('/api/runs/current').flush({ runIds: [waitingId] });
    http.expectOne((request) => request.url === '/api/runs/' + waitingId).flush(waitingRun());
    fixture.detectChanges();

    expect(element.textContent).toContain('ratio.error.confirmation-waiting');
    expect(composerOf(fixture).draft()).toBe('Keep me');
    expect(element.querySelector<HTMLButtonElement>('.ratio-confirm-approve')!.disabled).toBe(true);
  });

  it('shows the busy text on a 409', () => {
    const { fixture, element } = render();
    sendTyped(fixture, 'Hello');

    TestBed.inject(HttpTestingController).expectOne('/api/runs').flush(null, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();

    expect(element.querySelector('#ratio-chat-error')?.textContent).toContain('ratio.error.busy');
  });

  it('shows the notices about writing calls with the app name, kept when the run stopped, and never with a button', async () => {
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', {
      'ratio.call.outcome-unknown': 'may have been carried out, check in {{app}} ({{tool}})',
      'ratio.call.new-confirmation-needed': 'not carried out in {{app}}, confirm again',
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
          { kind: 'OutcomeUnknown', app: 'Dictor', tool: 'create_draft' },
          { kind: 'NewConfirmationNeeded', app: 'Dictor', tool: 'create_draft' },
        ],
      },
    ]);
    fixture.detectChanges();

    const notices = Array.from(element.querySelectorAll('.ratio-call-notice'));
    expect(notices.map((node) => node.textContent?.trim())).toEqual([
      'may have been carried out, check in Dictor (ratio.tool.create_draft)',
      'not carried out in Dictor, confirm again',
    ]);
    expect(notices[0].classList.contains('ratio-call-notice-unknown')).toBe(true);
    expect(notices[1].classList.contains('ratio-call-notice-unknown')).toBe(false);
    expect(notices.some((node) => node.querySelector('button') !== null)).toBe(false);
    expect(element.querySelector('.ratio-confirm-card')).toBeNull();
    expect(element.querySelector('.ratio-stop')).not.toBeNull();
  });

  it('keeps Cancel usable while a confirmed call runs and blocks a second decision', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();

    TestBed.tick();
    (element.querySelector('.ratio-confirm-approve') as HTMLButtonElement).click();
    fixture.detectChanges();
    const controller = TestBed.inject(HttpTestingController);
    const decision = controller.expectOne(`/api/runs/${RUN_ID}/confirmations/${PENDING_ID}`);

    expect((element.querySelector('.ratio-confirm-approve') as HTMLButtonElement).disabled).toBe(true);
    expect(element.querySelector('#ratio-chat-working')).not.toBeNull();
    const cancel = element.querySelector('.kc-bar-stop') as HTMLButtonElement;
    expect(cancel.disabled).toBe(false);
    cancel.click();
    controller.expectOne(`/api/runs/${RUN_ID}/cancel`).flush({ ...waitingRun(), status: 'Working' });
    decision.flush({
      ...waitingRun(),
      status: 'Stopped',
      stopReason: 'Cancelled',
      pending: [],
      callNotices: [{ kind: 'OutcomeUnknown', app: 'Dictor', tool: 'create_draft' }],
    });
    fixture.detectChanges();

    expect(element.querySelector('.ratio-call-notice')?.textContent).toContain('ratio.call.outcome-unknown');
    expect(element.querySelector('.ratio-stop')?.textContent).toContain('ratio.stop.cancelled');
    expect(element.querySelector('.kc-bar-stop')).toBeNull();
  });

  it('warns on a card whose tool had an earlier call with an unknown outcome', () => {
    const { fixture, element } = render();
    const run = waitingRun();
    fixture.componentInstance.runs.set([{ ...run, pending: [{ ...run.pending[0], earlierCallMayHaveRun: true }] }]);
    fixture.detectChanges();

    expect(element.querySelector('.ratio-confirm-warning')?.textContent).toContain('ratio.confirm.earlier-may-have-run');
  });

  it('heads the card of a reading tool as looking something up', () => {
    const { fixture, element } = render();
    const run = waitingRun();
    fixture.componentInstance.runs.set([{ ...run, pending: [{ ...run.pending[0], reads: true }] }]);
    fixture.detectChanges();

    expect(element.querySelector('.ratio-confirm-title')?.textContent).toContain('ratio.confirm.title-read');
  });

  it('says on a card why it asks', () => {
    const { fixture, element } = render();
    const run = waitingRun();
    fixture.componentInstance.runs.set([{ ...run, pending: [{ ...run.pending[0], reason: 'ForeignContentOutward' }] }]);
    fixture.detectChanges();

    expect(element.querySelector('.ratio-confirm-reason')?.textContent).toContain('mcp-client.');
  });

  it('shows the notices as hints whose button opens the settings section that fixes them', () => {
    const { fixture, element } = render();
    const opened: string[] = [];
    fixture.componentInstance.openSettings.subscribe((section) => opened.push(section));
    fixture.componentInstance.runs.set([
      { ...waitingRun(), notices: [{ kind: 'NotConnected', app: 'Auditus' }, { kind: 'NoModel', app: '' }] },
    ]);
    fixture.detectChanges();

    const links = Array.from(element.querySelectorAll('.ratio-notice-link')) as HTMLButtonElement[];
    expect(links.map((link) => link.textContent?.trim())).toEqual(['ratio.notice.open-ai', 'ratio.notice.open-mcp-client']);
    links.forEach((link) => link.click());
    expect(opened).toEqual(['ai', 'mcp-client']);
  });

  it('shows the working indicator while a run works and names the confirmed call while a decision is on its way', () => {
    const { fixture, element } = render();
    expect(element.querySelector('#ratio-chat-working')).toBeNull();

    fixture.componentInstance.runs.set([{ ...waitingRun(), status: 'Working', pending: [] }]);
    fixture.detectChanges();
    expect(element.querySelector('#ratio-chat-working')?.textContent).toContain('ratio.chat.working');
    expect(element.querySelector('#ratio-chat-working .spinner-border')).not.toBeNull();

    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();
    expect(element.querySelector('#ratio-chat-working')).toBeNull();
    TestBed.tick();
    (element.querySelector('.ratio-confirm-approve') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(element.querySelector('#ratio-chat-working')?.textContent).toContain('ratio.chat.working-confirmed');
    TestBed.inject(HttpTestingController)
      .expectOne(`/api/runs/${RUN_ID}/confirmations/${PENDING_ID}`)
      .flush({ ...waitingRun(), status: 'Answered', pending: [] });
  });

  it('marks the owner and Ratio messages differently', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();

    const messages = Array.from(element.querySelectorAll('.ratio-message'));
    expect(messages[0].classList.contains('ratio-message-owner')).toBe(true);
    expect(messages[1].classList.contains('ratio-message-assistant')).toBe(true);
  });

  it('shows the exact stored arguments, character for character', () => {
    const { fixture, element } = render();
    const run = waitingRun();
    const exact = '{"text":"Dear  team\\n","amount":1.50,"tag":"<b>x</b>"}';
    fixture.componentInstance.runs.set([{ ...run, pending: [{ ...run.pending[0], arguments: exact }] }]);
    fixture.detectChanges();

    const block = element.querySelector('.ratio-confirm-arguments');
    expect(block?.textContent).toBe(exact);
    expect(block?.querySelector('b')).toBeNull();
  });

  it('names the tool once when the display name is missing or equals the raw name', () => {
    const { fixture, element } = render();
    const run = waitingRun();
    fixture.componentInstance.runs.set([{ ...run, pending: [{ ...run.pending[0], title: 'create_draft' }] }]);
    fixture.detectChanges();

    expect(element.querySelector('.ratio-confirm-tool')?.textContent?.trim()).toBe('create_draft');
  });

  it('shows the display name and the raw name when they differ', () => {
    const { fixture, element } = render();
    const run = waitingRun();
    fixture.componentInstance.runs.set([{ ...run, pending: [{ ...run.pending[0], title: 'Create a draft' }] }]);
    fixture.detectChanges();

    const tool = element.querySelector('.ratio-confirm-tool');
    expect(tool?.textContent).toContain('Create a draft');
    expect(tool?.querySelector('.ratio-confirm-tool-raw')?.textContent).toBe('create_draft');
  });

  it('shows no warning on a card without an earlier unknown outcome', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();

    expect(element.querySelector('.ratio-confirm-warning')).toBeNull();
  });

  it('reads the run again when a decision request fails, so a notice from the server is not missed', () => {
    const { fixture, element } = render();
    fixture.componentInstance.runs.set([waitingRun()]);
    fixture.detectChanges();

    TestBed.tick();
    (element.querySelector('.ratio-confirm-approve') as HTMLButtonElement).click();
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
      callNotices: [{ kind: 'OutcomeUnknown', app: 'Dictor', tool: 'create_draft' }],
    });
    fixture.detectChanges();

    expect(element.querySelector('.ratio-confirm-card')).toBeNull();
    expect(element.querySelector('.ratio-call-notice')?.textContent).toContain('ratio.call.outcome-unknown');
    expect(element.querySelector('#ratio-chat-error')?.textContent).toContain('ratio.error.failed');
    expect(element.querySelector('.ratio-decision-trace')).toBeNull();
  });

  describe('composer', () => {
    async function renderWithBlocks(segments: RequestSegment[]) {
      const translate = TestBed.inject(TranslateService);
      translate.setTranslation('en', {
        'ratio.chat.segment-remove-pasted': 'Remove pasted text {{n}}',
        'ratio.chat.segment-remove-speech': 'Remove written text {{n}}',
      });
      await firstValueFrom(translate.use('en'));
      const { fixture, element } = render();
      composerOf(fixture).segments.set(segments);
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

      const labels = Array.from(element.querySelectorAll('.kc-bar-item-remove')).map((button) => button.getAttribute('aria-label'));
      expect(labels).toEqual(['Remove written text 1', 'Remove pasted text 1', 'Remove written text 2', 'Remove pasted text 2']);
    });

    it('ties the textarea to the block list with aria-describedby only while the list exists', async () => {
      const { element } = await renderWithBlocks([]);
      expect(chatInput(element).hasAttribute('aria-describedby')).toBe(false);
      expect(element.querySelector('#ratio-chat-segments')).toBeNull();

      const withBlocks = await renderWithBlocks([{ kind: 'Pasted', text: 'Figures' }]);
      const describedBy = chatInput(withBlocks.element).getAttribute('aria-describedby');
      expect(describedBy).toBe('ratio-chat-segments');
      expect(withBlocks.element.querySelector(`#${describedBy}`)).not.toBeNull();
    });

    it('turns pasted text into a marked read-only block and sends the segments in order', () => {
      const { fixture, element } = render();
      type(element, 'Summarise this: ');
      const input = chatInput(element);
      input.setSelectionRange(input.value.length, input.value.length);
      const paste = pasteEvent('Quarterly figures');
      input.dispatchEvent(paste);
      fixture.detectChanges();

      expect(paste.defaultPrevented).toBe(true);
      expect(input.value).toBe('');
      expect(element.querySelector('.kc-bar-item-pasted .kc-bar-item-text')?.textContent).toBe('Quarterly figures');
      expect(element.querySelector('.kc-bar-item-pasted .kc-bar-item-label')?.textContent).toContain('ratio.chat.pasted-label');
      expect(element.querySelector('.kc-bar-item-pasted textarea, .kc-bar-item-pasted input, .kc-bar-item-pasted [contenteditable]')).toBeNull();

      type(element, 'Thanks');
      fixture.detectChanges();
      (element.querySelector(SEND_BUTTON) as HTMLButtonElement).click();
      const request = TestBed.inject(HttpTestingController).expectOne('/api/runs');
      expect(request.request.body).toEqual({
        segments: [
          { kind: 'Speech', text: 'Summarise this: ' },
          { kind: 'Pasted', text: 'Quarterly figures' },
          { kind: 'Speech', text: 'Thanks' },
        ],
        continueRunId: null,
        pageReach: 'Own',
      });
      request.flush({ ...waitingRun(), pending: [] });
      fixture.detectChanges();
      expect(element.querySelector('#ratio-chat-segments')).toBeNull();
    });

    it('keeps the text after the caret as the draft when a paste lands in the middle: the draft and the field stay equal', () => {
      const { fixture, element } = render();
      type(element, 'Before after');
      const input = chatInput(element);
      input.setSelectionRange(7, 7);
      input.dispatchEvent(pasteEvent('PASTE'));
      fixture.detectChanges();

      expect(composerOf(fixture).segments()).toEqual([
        { kind: 'Speech', text: 'Before ' },
        { kind: 'Pasted', text: 'PASTE' },
      ]);
      expect(composerOf(fixture).draft()).toBe('after');
      expect(input.value).toBe('after');
    });

    it('sends the text that stayed after a diverted paste as Speech after the block', () => {
      const { fixture, element } = render();
      type(element, 'Before after');
      const input = chatInput(element);
      input.setSelectionRange(7, 7);
      input.dispatchEvent(pasteEvent('PASTE'));
      fixture.detectChanges();
      (element.querySelector(SEND_BUTTON) as HTMLButtonElement).click();

      const request = TestBed.inject(HttpTestingController).expectOne('/api/runs');
      expect(request.request.body).toEqual({
        segments: [
          { kind: 'Speech', text: 'Before ' },
          { kind: 'Pasted', text: 'PASTE' },
          { kind: 'Speech', text: 'after' },
        ],
        continueRunId: null,
        pageReach: 'Own',
      });
      request.flush({ ...waitingRun(), pending: [] });
    });

    describe('dictation announced by the bar', () => {
      function dictate(fixture: ReturnType<typeof render>['fixture'], text: string, correction: 'skipped' | 'corrected' = 'skipped'): void {
        composerOf(fixture).speech.transcripts.next({ text, beforeCleanup: null, correction });
        fixture.detectChanges();
      }

      it('inserts the text at the caret, keeps the draft and the field equal and adds a separating space after a word', () => {
        const { fixture, element } = render();
        type(element, 'Call Anna');
        const input = chatInput(element);
        input.setSelectionRange(9, 9);
        dictate(fixture, 'tomorrow');

        expect(composerOf(fixture).draft()).toBe('Call Anna tomorrow');
        expect(input.value).toBe('Call Anna tomorrow');
        expect(composerOf(fixture).segments()).toEqual([]);
      });

      it('replaces the selection and keeps the text behind it', () => {
        const { fixture, element } = render();
        type(element, 'Call X now');
        const input = chatInput(element);
        input.setSelectionRange(5, 6);
        dictate(fixture, 'Anna');

        expect(composerOf(fixture).draft()).toBe('Call Anna now');
        expect(input.value).toBe('Call Anna now');
      });

      it('inserts the first dictation without a separator and ignores a blank one', () => {
        const { fixture, element } = render();
        dictate(fixture, '   ');
        expect(composerOf(fixture).draft()).toBe('');

        dictate(fixture, 'Hello', 'corrected');
        expect(composerOf(fixture).draft()).toBe('Hello');
        expect(chatInput(element).value).toBe('Hello');
      });

      it('turns a dictation whose origin the table maps to Pasted into a block exactly like a paste', () => {
        const { fixture, element } = render();
        type(element, 'Before after');
        const input = chatInput(element);
        input.setSelectionRange(7, 7);
        const bar = fixture.debugElement.query(By.directive(KcBarComponent)).componentInstance as KcBarComponent;
        bar.dictated.emit({ text: 'FOREIGN', origin: KcBarOrigin.FOREIGN, beforeCleanup: null });
        fixture.detectChanges();

        expect(composerOf(fixture).segments()).toEqual([
          { kind: 'Speech', text: 'Before ' },
          { kind: 'Pasted', text: 'FOREIGN' },
        ]);
        expect(composerOf(fixture).draft()).toBe('after');
        expect(input.value).toBe('after');
      });
    });

    it('writes back the text the field asks for after a taken-back hold-to-talk space', () => {
      const { fixture } = render();
      const field = fixture.debugElement.query(By.directive(KcBarFieldDirective)).injector.get(KcBarFieldDirective);
      field.textRestored.emit('before the space');
      fixture.detectChanges();

      expect(composerOf(fixture).draft()).toBe('before the space');
    });

    it('asks for the speech status when it opens and draws the microphone once the recognition is ready', () => {
      const { fixture, element } = render();
      const http = TestBed.inject(HttpTestingController);

      http.expectOne(SPEECH_STATUS_URL).flush(READY_STATUS);
      fixture.detectChanges();

      expect(composerOf(fixture).speech.available()).toBe(true);
      expect(element.querySelector('.kc-bar-microphone')).not.toBeNull();
    });

    it('keeps the microphone in the row, locked, when the speech service does not answer, and puts the hint in a closed popover instead of the row', () => {
      const { fixture, element } = render();

      TestBed.inject(HttpTestingController).expectOne(SPEECH_STATUS_URL).flush(UNREACHABLE_STATUS);
      fixture.detectChanges();

      const microphone = element.querySelector('.kc-bar-row .kc-bar-microphone') as HTMLButtonElement;
      const hint = element.querySelector('.kc-bar-speech-hint') as HTMLElement;
      expect(composerOf(fixture).speech.available()).toBe(false);
      expect(microphone.getAttribute('aria-disabled')).toBe('true');
      expect(element.querySelector('.kc-bar-row > .kc-bar-speech-message')).toBeNull();
      expect(element.querySelector('.kc-bar-row > kc-speech-local-unreachable-hint')).toBeNull();
      expect(hint.classList.contains('kc-bar-speech-hint-open')).toBe(false);
      expect(microphone.getAttribute('aria-describedby')).toBe(hint.id);
    });

    it('opens the hint only on a click of the locked microphone, never on hover', () => {
      const { fixture, element } = render();
      TestBed.inject(HttpTestingController).expectOne(SPEECH_STATUS_URL).flush(UNREACHABLE_STATUS);
      fixture.detectChanges();
      const hint = element.querySelector('.kc-bar-speech-hint') as HTMLElement;

      (element.querySelector('.kc-bar-microphone-wrap') as HTMLElement).dispatchEvent(new Event('mouseenter'));
      fixture.detectChanges();
      expect(hint.classList.contains('kc-bar-speech-hint-open')).toBe(false);

      (element.querySelector('.kc-bar-microphone') as HTMLButtonElement).click();
      fixture.detectChanges();
      expect(hint.classList.contains('kc-bar-speech-hint-open')).toBe(true);
    });

    it('asks for the speech status again after the speech settings changed', () => {
      const { fixture } = render();
      const http = TestBed.inject(HttpTestingController);
      http.expectOne(SPEECH_STATUS_URL).flush({ ...READY_STATUS, ready: false });

      TestBed.inject(SpeechSettingsRevisionService).changed();
      fixture.detectChanges();

      http.expectOne(SPEECH_STATUS_URL).flush(READY_STATUS);
      expect(composerOf(fixture).speech.available()).toBe(true);
    });
    it('draws the microphone locked while the speech recognition is not available, and keeps the page usable', () => {
      const { fixture, element } = render();

      expect(composerOf(fixture).speech.available()).toBe(false);
      expect(element.querySelector('.kc-bar-microphone')?.getAttribute('aria-disabled')).toBe('true');
      type(element, 'Works without speech');
      fixture.detectChanges();
      expect((element.querySelector(SEND_BUTTON) as HTMLButtonElement).disabled).toBe(false);
    });

    it('draws the frame as the conduct role with the Ratio role name and keeps Ctrl+Enter from doing anything special', () => {
      const { fixture, element } = render();
      const row = element.querySelector('.kc-bar-row') as HTMLElement;

      expect(row.classList.contains('kc-bar-role-conduct')).toBe(true);
      expect(row.querySelector('.kc-bar-role-icon')?.getAttribute('title')).toBe('ratio.role');
      type(element, 'Draft');
      fixture.detectChanges();
      const ctrlEnter = new KeyboardEvent('keydown', { key: 'Enter', ctrlKey: true, bubbles: true, cancelable: true });
      chatInput(element).dispatchEvent(ctrlEnter);
      TestBed.inject(HttpTestingController).expectNone('/api/runs');
    });

    it('removes a block with its button and sends only pasted text when nothing was typed', () => {
      const { fixture, element } = render();
      chatInput(element).dispatchEvent(pasteEvent('First'));
      chatInput(element).dispatchEvent(pasteEvent('Second'));
      fixture.detectChanges();

      (element.querySelector('.kc-bar-item-remove') as HTMLButtonElement).click();
      fixture.detectChanges();
      expect(composerOf(fixture).segments()).toEqual([{ kind: 'Pasted', text: 'Second' }]);
      expect((element.querySelector(SEND_BUTTON) as HTMLButtonElement).disabled).toBe(false);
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

      expect(element.querySelector('.ratio-message-pasted .ratio-message-text')?.textContent).toBe('PASTED');
      expect(Array.from(element.querySelectorAll('.ratio-message-text')).map((node) => node.textContent)).toEqual(['Look', 'PASTED']);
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
        sendTyped(fixture, 'Antworte immer kurz.');
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne('/api/runs').flush(answeredRun({ state: 'Pending' }));
        fixture.detectChanges();

        vi.advanceTimersByTime(1000);
        controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`).flush(answeredRun({ state: 'Done', offered: [memoryCandidate()] }));
        fixture.detectChanges();
        expect(element.querySelector('ratio-memory-candidate-card .ratio-memory-original')?.textContent).toContain('Antworte immer kurz.');
        expect(element.querySelector('ratio-memory-candidate-card .ratio-memory-original')?.textContent).toContain('Antworte immer kurz.');
        vi.advanceTimersByTime(3000);
        controller.expectNone((request) => request.url === `/api/runs/${RUN_ID}`);
      } finally {
        vi.useRealTimers();
      }
    });

    it('stops polling the memory after the poll limit and says nothing', () => {
      vi.useFakeTimers();
      try {
        const { fixture, element } = render();
        sendTyped(fixture, 'Hallo');
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne('/api/runs').flush(answeredRun({ state: 'Pending' }));

        for (let poll = 0; poll < MEMORY_POLL_LIMIT; poll++) {
          vi.advanceTimersByTime(1000);
          controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`).flush(answeredRun({ state: 'Pending' }));
        }

        vi.advanceTimersByTime(5000);
        controller.expectNone((request) => request.url === `/api/runs/${RUN_ID}`);
        fixture.detectChanges();
        expect(element.querySelector('ratio-run-memory')?.textContent?.trim()).toBe('');
      } finally {
        vi.useRealTimers();
      }
    });

    it.each([
      ['an expired run (404)', { status: 404, statusText: 'Not Found' }],
      ['a network error', { status: 0, statusText: 'Unknown Error' }],
    ])('stops polling and says nothing when the memory read keeps failing with %s', (_label, failure) => {
      vi.useFakeTimers();
      try {
        const { fixture, element } = render();
        sendTyped(fixture, 'Hallo');
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne('/api/runs').flush(answeredRun({ state: 'Pending' }));

        vi.advanceTimersByTime(1000);
        for (let attempt = 0; attempt < POLL_RETRIES; attempt++) {
          controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`).flush(null, failure);
          fixture.detectChanges();
          vi.advanceTimersByTime(2000);
        }

        controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`).flush(null, failure);
        fixture.detectChanges();
        expect(element.querySelector('ratio-run-memory')?.textContent?.trim()).toBe('');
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
        sendTyped(fixture, 'Hallo');
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne('/api/runs').flush(answeredRun({ state: 'Pending' }));

        vi.advanceTimersByTime(1000);
        controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`).flush(null, { status: 0, statusText: 'Unknown Error' });
        fixture.detectChanges();

        vi.advanceTimersByTime(2000);
        controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`).flush(answeredRun({ state: 'Done', offered: [memoryCandidate()] }));
        fixture.detectChanges();
        expect(element.querySelector('.ratio-run-memory-notice')).toBeNull();
        expect(element.querySelector('ratio-memory-candidate-card .ratio-memory-original')?.textContent).toContain('Antworte immer kurz.');
      } finally {
        vi.useRealTimers();
      }
    });

    it('drops an offered candidate once the owner kept it', () => {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([answeredRun({ state: 'Done', offered: [memoryCandidate()] })]);
      fixture.detectChanges();

      (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
      TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush(memoryOverview([memoryItem()]));
      fixture.detectChanges();

      expect(element.querySelector('ratio-memory-candidate-card')).toBeNull();
    });

    it('drops the offered candidate that lapsed because the replaced item changed meanwhile', () => {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([answeredRun({ state: 'Done', offered: [memoryCandidate({ replacesItemId: ITEM_ID, replacesText: 'Old text.' })] })]);
      fixture.detectChanges();

      (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
      const controller = TestBed.inject(HttpTestingController);
      controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush({ code: 'ReplacedItemChanged' }, { status: 409, statusText: 'Conflict' });
      controller
        .expectOne('/api/memory')
        .flush(memoryOverview([memoryItem({ text: 'Edited text.' })], [], [memoryCandidate({ replacesItemId: ITEM_ID, replacesText: 'Edited text.', status: 'Expired' })]));
      fixture.detectChanges();

      expect(element.querySelector('ratio-memory-candidate-card')).toBeNull();
    });

    describe('the lapse notice of a change card', () => {
      const SECOND_CANDIDATE_ID = '55555555-5555-5555-5555-555555555555';
      const LAPSE_NOTICE = '.ratio-run-memory-lapsed';

      function lapseFirstCard(): ReturnType<typeof render> {
        const rendered = render();
        rendered.fixture.componentInstance.runs.set([
          answeredRun({
            state: 'Done',
            offered: [memoryCandidate({ replacesItemId: ITEM_ID, replacesText: 'Old text.' }), memoryCandidate({ id: SECOND_CANDIDATE_ID, proposedText: 'Second.' })],
          }),
        ]);
        rendered.fixture.detectChanges();
        (rendered.element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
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

        expect(element.querySelectorAll('ratio-memory-candidate-card').length).toBe(1);
        const notice = element.querySelector(LAPSE_NOTICE) as HTMLElement;
        expect(notice.textContent).toContain('ratio.memory.error.replaced-changed');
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

        (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
        fixture.detectChanges();

        TestBed.inject(HttpTestingController).expectOne(`/api/memory/candidates/${SECOND_CANDIDATE_ID}/decision`);
        expect(element.querySelector(LAPSE_NOTICE)).toBeNull();
      });

      it('goes when a new run starts', () => {
        const { fixture, element } = lapseFirstCard();

        sendTyped(fixture, 'Next');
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

        (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush({ code }, { status: 409, statusText: 'Conflict' });
        controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`).flush(answeredRun({ state: 'Done', offered: [memoryCandidate()] }));
        fixture.detectChanges();

        expect(element.querySelector(LAPSE_NOTICE)).toBeNull();
        expect(element.querySelector('ratio-memory-candidate-card .ratio-memory-error')).not.toBeNull();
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
        expect(element.querySelectorAll('ratio-memory-candidate-card').length).toBe(1);

        backToMain(fixture);
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne(runReads()).flush(answeredRun({ state: 'Done', offered: [] }));
        fixture.detectChanges();

        expect(element.querySelector('ratio-memory-candidate-card')).toBeNull();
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

        (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush({ code }, { status: 409, statusText: 'Conflict' });
        controller.expectOne(runReads()).flush(answeredRun({ state: 'Done', offered: [memoryCandidate()], capReached: true }));
        fixture.detectChanges();

        expect(element.querySelector('ratio-memory-candidate-card .ratio-memory-error')).not.toBeNull();
        expect(element.querySelector('.ratio-run-memory-notice')?.textContent).toContain('ratio.memory.cap-reached');
        controller.expectNone(runReads());
      });

      it('drops the card after a refusal when the fresh memory part no longer offers it', () => {
        const { fixture, element } = render();
        fixture.componentInstance.runs.set([answeredRun({ state: 'Done', offered: [memoryCandidate()] })]);
        fixture.detectChanges();

        (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush({ code: 'NotAllowed' }, { status: 409, statusText: 'Conflict' });
        controller.expectOne(runReads()).flush(answeredRun({ state: 'Done', offered: [] }));
        fixture.detectChanges();

        expect(element.querySelector('ratio-memory-candidate-card')).toBeNull();
      });

      it('reads the run only after a 409, not after another failure', () => {
        const { fixture, element } = render();
        fixture.componentInstance.runs.set([answeredRun({ state: 'Done', offered: [memoryCandidate()] })]);
        fixture.detectChanges();

        (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
        const controller = TestBed.inject(HttpTestingController);
        controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush(null, { status: 500, statusText: 'Server Error' });

        controller.expectNone(runReads());
      });
    });

    it.each(['None', 'Pending', 'NotNoted', 'Late', 'Done'] as const)('says nothing under a run while nothing was remembered or proposed (%s)', (state) => {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([answeredRun({ state })]);
      fixture.detectChanges();

      expect(element.querySelector('ratio-run-memory')?.textContent?.trim()).toBe('');
    });

    it('shows a directly stored item with Undo, the active items of the run and the notices', () => {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([
        answeredRun({ state: 'NotNoted', stored: [memoryItem()], activeItems: [activeItem({ kind: 'Project', matchedKeywords: ['Atlas'] })], capReached: true }),
        { ...answeredRun({ state: 'Unavailable' }), id: 'second' },
      ]);
      fixture.detectChanges();

      expect(element.querySelector('ratio-memory-item-card .ratio-memory-withdraw')?.textContent).toContain('ratio.memory.undo');
      expect(element.querySelector('.ratio-run-memory-active summary')?.textContent).toContain('ratio.memory.active-in-run');
      expect(element.querySelector('.ratio-run-memory-active li .ratio-memory-text')?.textContent).toContain('Keep answers short.');
      expect(element.querySelector('.ratio-run-memory-active li .ratio-memory-original')?.textContent).toContain('Antworte immer kurz.');
      expect(element.querySelector('.ratio-run-memory-active li .ratio-memory-original-label')?.textContent).toContain('ratio.memory.original');
      const spaced = (selector: string) => element.querySelector(`.ratio-run-memory-active li ${selector}`)?.textContent?.replace(/\s+/g, ' ').trim();
      expect(spaced('.ratio-memory-version')).toBe('ratio.memory.version Keep answers short.');
      expect(spaced('.ratio-memory-original')).toBe('ratio.memory.original Antworte immer kurz.');
      const notices = Array.from(element.querySelectorAll('.ratio-run-memory-notice')).map((node) => node.textContent?.trim());
      expect(notices).toEqual(['ratio.memory.cap-reached', 'ratio.memory.unavailable']);
      expect(element.querySelector('.ratio-run-memory-contradiction')).toBeNull();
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

      const rows = Array.from(element.querySelectorAll('.ratio-run-memory-active li'));
      expect(rows.length).toBe(1);
      expect(rows[0].querySelector('.ratio-memory-kind')?.textContent).toContain('ratio.memory.kind.project');
      expect(rows[0].querySelector('.ratio-memory-hint')?.textContent).toContain('ratio.memory.keywords.matched');
      expect(rows[0].querySelector('.ratio-memory-hint')?.textContent).toContain('Atlas, Ende März');
      const order = Array.from(rows[0].children).map((child) => child.className.split(' ')[0]);
      expect(order.indexOf('ratio-memory-kind')).toBeLessThan(order.indexOf('ratio-memory-version'));
      expect(order.indexOf('ratio-memory-original')).toBeLessThan(order.indexOf('ratio-memory-version'));
      expect(order.indexOf('ratio-memory-hint')).toBeGreaterThan(order.indexOf('ratio-memory-version'));
    });

    it('says when more projects and decisions matched than fit and when pasted text named known ones, each as a status notice', () => {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([answeredRun({ state: 'Done', selectionCapped: true, pastedKeywordsSkipped: true })]);
      fixture.detectChanges();

      const notices = Array.from(element.querySelectorAll('.ratio-run-memory-notice'));
      expect(notices.map((node) => node.textContent?.trim())).toEqual(['ratio.memory.selection-capped', 'ratio.memory.pasted-keywords-skipped']);
      expect(notices.map((node) => node.getAttribute('role'))).toEqual(['status', 'status']);

      fixture.componentInstance.runs.set([answeredRun({ state: 'Done' })]);
      fixture.detectChanges();
      expect(element.querySelectorAll('.ratio-run-memory-notice').length).toBe(0);
    });

    it('keeps the stored item with Undo and says the rest of the conversation could not be checked', () => {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([answeredRun({ state: 'Done', stored: [memoryItem()], incomplete: true })]);
      fixture.detectChanges();

      expect(element.querySelector('ratio-memory-item-card .ratio-memory-withdraw')?.textContent).toContain('ratio.memory.undo');
      const notices = Array.from(element.querySelectorAll('.ratio-run-memory-notice')).map((node) => node.textContent?.trim());
      expect(notices).toEqual(['ratio.memory.incomplete']);
    });

    it('says that a command could not be noted next to what was noted, and says nothing without the flag', () => {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([answeredRun({ state: 'Done', stored: [memoryItem()], commandDiscarded: true })]);
      fixture.detectChanges();

      const notices = () => Array.from(element.querySelectorAll('.ratio-run-memory-notice')).map((node) => node.textContent?.trim());
      expect(notices()).toEqual(['ratio.memory.command-discarded']);

      fixture.componentInstance.runs.set([answeredRun({ state: 'Done', stored: [memoryItem()] })]);
      fixture.detectChanges();

      expect(notices()).toEqual([]);
    });

    describe('a pass that could not check', () => {
      const failed = { state: 'NotNoted' as const, checkFailed: true };
      const shownUnder = (...memories: Partial<RunView['memory']>[]) => {
        const { fixture, element } = render();
        fixture.componentInstance.runs.set(memories.map((memory, index) => ({ ...answeredRun(memory), id: `run-${index}` })));
        fixture.detectChanges();
        return Array.from(element.querySelectorAll('ratio-run-memory')).map((part) => part.textContent?.includes('ratio.memory.check-failed') ?? false);
      };

      it('says so under the run, although a run that noted nothing says nothing else', () => {
        expect(shownUnder(failed)).toEqual([true]);
        expect(shownUnder({ state: 'NotNoted' })).toEqual([false]);
      });

      it('says it once, under the last run of a series', () => {
        expect(shownUnder(failed, failed, failed)).toEqual([false, false, true]);
      });

      it('keeps the earlier line while the newest pass still runs, and over runs without a pass result', () => {
        expect(shownUnder(failed, { state: 'Pending' })).toEqual([true, false]);
        expect(shownUnder(failed, { state: 'Late' }, { state: 'None' }, failed)).toEqual([false, false, false, true]);
      });

      it.each<[string, Partial<RunView['memory']>]>([
        ['a pass that worked', { state: 'Done' }],
        ['a discarded command', { state: 'NotNoted', commandDiscarded: true }],
      ])('starts a new series after %s', (_name, between) => {
        expect(shownUnder(failed, between, failed)).toEqual([true, false, true]);
      });
    });

    const HINT = { storedItemId: ITEM_ID, oldItemId: 'old', oldText: 'Address customers informally.', oldQuote: 'Kunden duzen.' };
    const OTHER_ID = '55555555-5555-5555-5555-555555555555';

    function renderHint(mayContradict = [HINT], stored = [memoryItem()]) {
      const rendered = render();
      rendered.fixture.componentInstance.runs.set([answeredRun({ state: 'Done', stored, mayContradict })]);
      rendered.fixture.detectChanges();
      return rendered;
    }

    const naming = (id: string, proposedText: string) =>
      memoryCandidate({ id, proposedText, originQuote: proposedText, replacesItemId: ITEM_ID, replacesText: 'Address customers formally.' });

    it('asks no more on any other card once the earlier entry is withdrawn, also under another run, and keeps them savable', () => {
      const { fixture, element } = render();
      fixture.componentInstance.runs.set([
        answeredRun({ state: 'Done', offered: [naming(CANDIDATE_ID, 'First.'), naming(OTHER_ID, 'Second.')] }),
        { ...answeredRun({ state: 'Done', offered: [naming('third', 'Third.')] }), id: OTHER_ID },
      ]);
      fixture.detectChanges();
      const controller = TestBed.inject(HttpTestingController);

      (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
      controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush(memoryOverview([memoryItem({ status: 'Withdrawn' })]));
      fixture.detectChanges();

      expect(element.querySelectorAll('ratio-memory-candidate-card')).toHaveLength(2);
      expect(element.querySelector('.ratio-memory-replaces, .ratio-memory-keep-both')).toBeNull();
      (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
      const second = controller.expectOne(`/api/memory/candidates/${OTHER_ID}/decision`);
      expect(second.request.body).toEqual({ decision: 'Accept', text: null, keepBoth: true });
      second.flush(memoryOverview([memoryItem({ status: 'Withdrawn' })]));
    });

    const takeBack = (element: HTMLElement) => element.querySelector('.ratio-memory-contradiction-withdraw') as HTMLButtonElement;

    it('names the earlier sentence and the earlier entry, and only after them offers to take it back', () => {
      const { element } = renderHint();

      const notice = element.querySelector('.ratio-run-memory-contradiction') as HTMLElement;
      expect(notice.textContent).toContain('ratio.memory.contradicts-earlier');
      expect(notice.textContent).toContain('Kunden duzen.');
      expect(notice.textContent).toContain('Address customers informally.');
      const text = notice.textContent ?? '';
      expect(text.indexOf('ratio.memory.contradiction-withdraw')).toBeGreaterThan(text.indexOf('Address customers informally.'));
    });

    it('takes the earlier entry back with one click, says so and keeps saying it when the run is read again', () => {
      const { fixture, element } = renderHint([HINT, { ...HINT, storedItemId: OTHER_ID }], [memoryItem(), memoryItem({ id: OTHER_ID })]);

      takeBack(element).click();
      fixture.detectChanges();
      expect(takeBack(element).disabled).toBe(true);
      expectWithdraw('old').flush(memoryOverview([memoryItem(), memoryItem({ id: OTHER_ID })]));
      fixture.detectChanges();

      expect(takeBack(element)).toBeNull();
      expect(element.querySelectorAll('.ratio-run-memory-contradiction-withdrawn')).toHaveLength(2);
      fixture.componentInstance.runs.set([answeredRun({ state: 'Done', stored: [memoryItem(), memoryItem({ id: OTHER_ID })] })]);
      fixture.detectChanges();
      expect(element.querySelector('.ratio-run-memory-contradiction-withdrawn')?.textContent).toContain('ratio.memory.contradiction-withdrawn');
    });

    it('does not take back an earlier entry that reads differently by now and reads the run again', () => {
      const { fixture, element } = renderHint();
      const controller = TestBed.inject(HttpTestingController);

      takeBack(element).click();
      controller.expectOne('/api/memory').flush(memoryOverview([memoryItem({ id: 'old', text: 'Address customers by first name.' })]));
      fixture.detectChanges();

      controller.expectNone('/api/memory/items/old/withdraw');
      controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`);
      expect(element.querySelector('.ratio-run-memory-contradiction .ratio-memory-error')?.textContent).toContain('ratio.memory.error.changed-meanwhile');
      expect(takeBack(element).disabled).toBe(false);
    });

    it('shows the error text when taking it back fails and keeps the button', () => {
      const { fixture, element } = renderHint();

      takeBack(element).click();
      expectWithdraw('old').flush(null, { status: 500, statusText: 'Server Error' });
      fixture.detectChanges();

      expect(element.querySelector('.ratio-run-memory-contradiction .ratio-memory-error')?.textContent).toContain('ratio.memory.error.failed');
      expect(takeBack(element).disabled).toBe(false);
      expect(element.querySelector('.ratio-run-memory-contradiction-withdrawn')).toBeNull();
    });

    it('says the earlier entry was already gone, moves the focus there and reads the run again', async () => {
      const { fixture, element } = renderHint();
      document.body.appendChild(element);
      const controller = TestBed.inject(HttpTestingController);

      takeBack(element).click();
      expectWithdraw('old').flush(null, { status: 404, statusText: 'Not Found' });
      fixture.detectChanges();
      await fixture.whenStable();

      const line = element.querySelector('.ratio-run-memory-contradiction-withdrawn') as HTMLElement;
      expect(element.querySelector('.ratio-run-memory-contradiction')).toBeNull();
      expect(line.textContent).toContain('ratio.memory.contradiction-already-gone');
      expect(document.activeElement).toBe(line);
      controller.expectOne((request) => request.url === `/api/runs/${RUN_ID}`).flush(answeredRun({ state: 'Done', stored: [memoryItem()] }));
      fixture.detectChanges();
      expect(element.querySelector('.ratio-run-memory-contradiction-withdrawn')?.textContent).toContain('ratio.memory.contradiction-already-gone');
      element.remove();
    });

    it('drops the hint once the new entry is undone', () => {
      const { fixture, element } = renderHint();

      (element.querySelector('.ratio-memory-withdraw') as HTMLButtonElement).click();
      expectWithdraw(ITEM_ID).flush(memoryOverview([memoryItem({ status: 'Withdrawn' })]));
      fixture.detectChanges();

      expect(element.querySelector('.ratio-run-memory-contradiction')).toBeNull();
    });

    it('moves the focus to the line that says the earlier entry is withdrawn', async () => {
      const { fixture, element } = renderHint();
      document.body.appendChild(element);

      takeBack(element).click();
      expectWithdraw('old').flush(memoryOverview([memoryItem()]));
      fixture.detectChanges();
      await fixture.whenStable();

      expect(document.activeElement).toBe(element.querySelector('.ratio-run-memory-contradiction-withdrawn'));
      element.remove();
    });

    it('does not take it back with a held key', () => {
      const { element } = renderHint();
      const held = new KeyboardEvent('keydown', { key: 'Enter', repeat: true, bubbles: true, cancelable: true });

      takeBack(element).dispatchEvent(held);

      expect(held.defaultPrevented).toBe(true);
    });
  });
});
