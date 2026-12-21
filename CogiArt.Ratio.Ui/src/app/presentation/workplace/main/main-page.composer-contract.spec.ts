// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SpeechCorrectionOutcome } from '@cogiart/common/speech';
import { EMPTY_RUN_MEMORY } from '../../../domain/constants/memory.constants';
import { beforeInput, inputEvent, pasteEvent } from '../../../testing/input-events.testing';
import { composerOf } from '../../../testing/request-composer.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { MainPageComponent } from './main-page.component';
import { RequestSegment } from '../../../domain/models/runs/request-segment.interface';
import { RunView } from '../../../domain/models/runs/run-view.interface';

const RUN_ID = '11111111-1111-1111-1111-111111111111';
const SEND_BUTTON = '.kc-bar-send';
const RUNS_URL = '/api/runs';

function run(status: RunView['status'], pendingCount = 0): RunView {
  return {
    id: RUN_ID,
    status,
    stopReason: 'None',
    messages: [],
    messageCount: 0,
    pending: Array.from({ length: pendingCount }, (_, index) => ({
      id: `pending-${index}`,
      connectionName: 'Dictor',
      toolName: 'create_draft',
      title: null,
      arguments: '{}',
      expiresUtc: '2026-12-18T12:00:00Z',
      earlierCallMayHaveRun: false,
    })),
    notices: [],
    callNotices: [],
    memory: EMPTY_RUN_MEMORY,
  };
}

describe('Composer contract of the main page: what the owner writes, how it is sent and when it is locked', () => {
  let fixture: ComponentFixture<MainPageComponent>;
  let element: HTMLElement;
  let field: HTMLTextAreaElement;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [MainPageComponent], providers: ratioTestProviders() });
    fixture = TestBed.createComponent(MainPageComponent);
    fixture.detectChanges();
    element = fixture.nativeElement as HTMLElement;
    field = element.querySelector('#ratio-chat-input') as HTMLTextAreaElement;
  });

  afterEach(() => {
    const http = TestBed.inject(HttpTestingController);
    http.match('/api/speech/status');
    http.verify();
  });

  function typeText(text: string): void {
    field.dispatchEvent(beforeInput('insertText', text));
    field.value += text;
    field.dispatchEvent(inputEvent('insertText', text));
  }

  function caretAtEnd(): void {
    field.setSelectionRange(field.value.length, field.value.length);
  }

  function dictate(text: string): void {
    const speech = composerOf(fixture).speech;
    speech.transcripts.next({ text, beforeCleanup: null, correction: SpeechCorrectionOutcome.SKIPPED });
    TestBed.tick();
    fixture.detectChanges();
  }

  function submit(): RequestSegment[] {
    fixture.detectChanges();
    (element.querySelector(SEND_BUTTON) as HTMLButtonElement).click();
    const request = TestBed.inject(HttpTestingController).expectOne(RUNS_URL);
    const segments = (request.request.body as { segments: RequestSegment[] }).segments;
    request.flush(run('Answered'));
    fixture.detectChanges();
    return segments;
  }

  it('sends typed text as Speech', () => {
    typeText('Typed words');

    expect(submit()).toEqual([{ kind: 'Speech', text: 'Typed words' }]);
  });

  it('sends dictated text as Speech', () => {
    dictate('Dictated words');

    expect(field.value).toBe('Dictated words');
    expect(submit()).toEqual([{ kind: 'Speech', text: 'Dictated words' }]);
  });

  it('sends pasted text as a Pasted block and shows it as a block, not in the field', () => {
    field.dispatchEvent(pasteEvent('Pasted words'));
    fixture.detectChanges();

    expect(field.value).toBe('');
    expect(element.querySelectorAll('.ratio-chat-segment-pasted').length).toBe(1);
    expect(submit()).toEqual([{ kind: 'Pasted', text: 'Pasted words' }]);
  });

  it('sends typed, pasted and dictated text in the order it was written, each with its own kind', () => {
    typeText('Typed ');
    caretAtEnd();
    field.dispatchEvent(pasteEvent('PASTED'));
    fixture.detectChanges();
    dictate('spoken');

    expect(submit()).toEqual([
      { kind: 'Speech', text: 'Typed ' },
      { kind: 'Pasted', text: 'PASTED' },
      { kind: 'Speech', text: 'spoken' },
    ]);
  });

  it('empties the field, the blocks and the send button after a successful submit', () => {
    typeText('First ');
    caretAtEnd();
    field.dispatchEvent(pasteEvent('PASTED'));
    fixture.detectChanges();
    submit();

    expect(field.value).toBe('');
    expect(element.querySelector('#ratio-chat-segments')).toBeNull();
    expect((element.querySelector(SEND_BUTTON) as HTMLButtonElement).disabled).toBe(true);
  });

  it('keeps the text and the blocks when the request fails', () => {
    typeText('Keep me ');
    caretAtEnd();
    field.dispatchEvent(pasteEvent('KEPT'));
    fixture.detectChanges();
    (element.querySelector(SEND_BUTTON) as HTMLButtonElement).click();
    TestBed.inject(HttpTestingController).expectOne(RUNS_URL).flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(element.querySelectorAll('.ratio-chat-segment-pasted').length).toBe(1);
    expect(submit()).toEqual([
      { kind: 'Speech', text: 'Keep me ' },
      { kind: 'Pasted', text: 'KEPT' },
    ]);
  });

  it('does not send an empty or blank draft', () => {
    expect((element.querySelector(SEND_BUTTON) as HTMLButtonElement).disabled).toBe(true);
    typeText('   ');
    fixture.detectChanges();

    expect((element.querySelector(SEND_BUTTON) as HTMLButtonElement).disabled).toBe(true);
    TestBed.inject(HttpTestingController).expectNone(RUNS_URL);
  });

  it.each([
    ['a run works', run('Working')],
    ['a card waits for a decision', run('AwaitingConfirmation', 1)],
  ])('locks the field and the send button while %s, and keeps the draft', (_name, locking) => {
    typeText('Draft');
    fixture.componentInstance.runs.set([locking]);
    fixture.detectChanges();

    expect(field.disabled).toBe(true);
    expect((element.querySelector(SEND_BUTTON) as HTMLButtonElement | null)?.disabled ?? true).toBe(true);
    expect(field.value).toBe('Draft');

    fixture.componentInstance.runs.set([run('Answered')]);
    fixture.detectChanges();

    expect(field.disabled).toBe(false);
    expect(submit()).toEqual([{ kind: 'Speech', text: 'Draft' }]);
  });

  it('locks the field and the block buttons while a request is on its way', () => {
    field.dispatchEvent(pasteEvent('BLOCK'));
    typeText('x');
    fixture.detectChanges();
    (element.querySelector(SEND_BUTTON) as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(field.disabled).toBe(true);
    expect((element.querySelector('.ratio-chat-segment-remove') as HTMLButtonElement).disabled).toBe(true);
    TestBed.inject(HttpTestingController).expectOne(RUNS_URL).flush(run('Answered'));
  });

  it('does nothing on Escape: the draft, the blocks and the field stay and nothing is sent', () => {
    typeText('Draft ');
    caretAtEnd();
    field.dispatchEvent(pasteEvent('BLOCK'));
    fixture.detectChanges();
    const escape = new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true });
    field.dispatchEvent(escape);
    fixture.detectChanges();

    expect(escape.defaultPrevented).toBe(false);
    expect(field.value).toBe('');
    expect(element.querySelectorAll('.ratio-chat-segment-pasted').length).toBe(1);
    TestBed.inject(HttpTestingController).expectNone(RUNS_URL);
    expect(submit()).toEqual([
      { kind: 'Speech', text: 'Draft ' },
      { kind: 'Pasted', text: 'BLOCK' },
    ]);
  });
});
