// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SpeechCorrectionOutcome, SpeechInputController } from '@cogiart/common/speech';
import { EMPTY_RUN_MEMORY } from '../../../domain/constants/memory.constants';
import { beforeInput, compositionEnd, compositionStart, dropEvent, inputEvent, pasteEvent } from '../../../testing/input-events.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { MainPageComponent } from './main-page.component';
import { RequestSegment } from '../../../domain/models/runs/request-segment.interface';
import { RunView } from '../../../domain/models/runs/run-view.interface';

const RUN_ID = '11111111-1111-1111-1111-111111111111';
const SEND_BUTTON = '.kc-bar-send';

function answeredRun(): RunView {
  return {
    id: RUN_ID,
    status: 'Answered',
    stopReason: 'None',
    messages: [],
    messageCount: 0,
    pending: [],
    notices: [],
    callNotices: [],
    memory: EMPTY_RUN_MEMORY,
  };
}

describe('Rule 6 contract of the composer: the segments the page sends depend on the input event only', () => {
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

  function typeOn(inputType: string, value: string, data: string | null, beforeData: string | null = data): void {
    field.dispatchEvent(beforeInput(inputType, beforeData));
    field.value = value;
    field.dispatchEvent(inputEvent(inputType, data));
  }

  function typeText(text: string): void {
    typeOn('insertText', field.value + text, text);
  }

  function compose(before: string, after: string, steps: string[]): void {
    field.dispatchEvent(compositionStart());
    for (const data of steps) {
      typeOn('insertCompositionText', before + data + after, data);
    }
    field.dispatchEvent(compositionEnd(steps[steps.length - 1]));
  }

  function caretAtEnd(): void {
    field.setSelectionRange(field.value.length, field.value.length);
  }

  function dictate(text: string, correction: string): void {
    const speech = fixture.debugElement.injector.get(SpeechInputController);
    speech.transcripts.next({ text, beforeCleanup: null, correction: correction as typeof SpeechCorrectionOutcome.SKIPPED });
    TestBed.tick();
    fixture.detectChanges();
  }

  function sent(): RequestSegment[] {
    fixture.detectChanges();
    const button = element.querySelector(SEND_BUTTON) as HTMLButtonElement;
    expect(button.disabled).toBe(false);
    button.click();
    const request = TestBed.inject(HttpTestingController).expectOne('/api/runs');
    const segments = (request.request.body as { segments: RequestSegment[] }).segments;
    request.flush(answeredRun());
    return segments;
  }

  function pressEnter(init: KeyboardEventInit = {}): KeyboardEvent {
    const event = new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true, ...init });
    field.dispatchEvent(event);
    return event;
  }

  it('sends on Enter in the textarea with exactly one request', () => {
    typeText('Draft a letter');
    fixture.detectChanges();

    const event = pressEnter();

    expect(event.defaultPrevented).toBe(true);
    const request = TestBed.inject(HttpTestingController).expectOne('/api/runs');
    expect((request.request.body as { segments: RequestSegment[] }).segments).toEqual([{ kind: 'Speech', text: 'Draft a letter' }]);
    request.flush(answeredRun());
  });

  it('adds a line break typed as Speech on Shift+Enter and sends nothing', () => {
    typeText('a');
    fixture.detectChanges();

    const event = pressEnter({ shiftKey: true });
    typeOn('insertLineBreak', 'a\n', null);

    expect(event.defaultPrevented).toBe(false);
    TestBed.inject(HttpTestingController).expectNone('/api/runs');
    expect(sent()).toEqual([{ kind: 'Speech', text: 'a\n' }]);
  });

  it('sends nothing on Ctrl+Enter', () => {
    typeText('Draft');
    fixture.detectChanges();

    const event = pressEnter({ ctrlKey: true });

    expect(event.defaultPrevented).toBe(false);
    TestBed.inject(HttpTestingController).expectNone('/api/runs');
  });

  it.each([
    ['isComposing', { isComposing: true }],
    ['keyCode 229', { keyCode: 229 }],
  ])('never sends on Enter during an input method composition (%s)', (_name, init) => {
    typeText('Draft');
    fixture.detectChanges();

    const event = pressEnter(init);

    expect(event.defaultPrevented).toBe(false);
    TestBed.inject(HttpTestingController).expectNone('/api/runs');
  });

  it('does nothing on Enter while canSend is false because the run works', () => {
    typeText('Draft');
    fixture.componentInstance.runs.set([{ ...answeredRun(), status: 'Working' }]);
    fixture.detectChanges();

    pressEnter();

    TestBed.inject(HttpTestingController).expectNone('/api/runs');
    expect(fixture.componentInstance.canSend()).toBe(false);
  });

  it('sends typed text as Speech', () => {
    typeText('Draft a letter');

    expect(sent()).toEqual([{ kind: 'Speech', text: 'Draft a letter' }]);
  });

  it('sends a multi-step composition as Speech', () => {
    compose('', '', ['k', 'ka', 'か']);

    expect(sent()).toEqual([{ kind: 'Speech', text: 'か' }]);
  });

  it('sends pasted text as a Pasted block', () => {
    field.dispatchEvent(pasteEvent('Quarterly figures'));

    expect(sent()).toEqual([{ kind: 'Pasted', text: 'Quarterly figures' }]);
  });

  it('sends dropped text as a Pasted block', () => {
    field.dispatchEvent(dropEvent('Dragged text'));

    expect(sent()).toEqual([{ kind: 'Pasted', text: 'Dragged text' }]);
  });

  it('sends text of an unknown input type as a Pasted block', () => {
    field.dispatchEvent(beforeInput('insertReplacementText', 'the'));

    expect(sent()).toEqual([{ kind: 'Pasted', text: 'the' }]);
  });

  it('sends text set without any event, as a programmatic prefill, as Pasted and never as Speech', () => {
    fixture.componentInstance.draft.set('Prefilled');

    expect(sent()).toEqual([{ kind: 'Pasted', text: 'Prefilled' }]);
  });

  it('sends a prefill that follows typed text as Pasted and keeps the typed words as Speech', () => {
    typeText('Words ');
    fixture.componentInstance.draft.set('Words PREFILL');

    expect(sent()).toEqual([
      { kind: 'Speech', text: 'Words ' },
      { kind: 'Pasted', text: 'PREFILL' },
    ]);
  });

  it('never turns a programmatic prefill into Speech when a paste follows it', () => {
    fixture.componentInstance.draft.set('Words PREFILL');
    fixture.detectChanges();
    caretAtEnd();
    field.dispatchEvent(pasteEvent('X'));

    const segments = sent();
    expect(segments.some((segment) => segment.kind === 'Speech' && segment.text.includes('PREFILL'))).toBe(false);
    expect(segments.map((segment) => segment.text).join('')).toBe('Words PREFILLX');
  });

  it('never turns a prefill into Speech when a paste lands before it', () => {
    fixture.componentInstance.draft.set('PREFILL');
    fixture.detectChanges();
    field.setSelectionRange(0, 0);
    field.dispatchEvent(pasteEvent('X'));

    const segments = sent();
    expect(segments.some((segment) => segment.kind === 'Speech' && segment.text.includes('PREFILL'))).toBe(false);
  });

  it.each(['insertLineBreak', 'insertParagraph'])('sends exactly a line break from %s as Speech', (inputType) => {
    typeText('a');
    typeOn(inputType, 'a\n', null);

    expect(sent()).toEqual([{ kind: 'Speech', text: 'a\n' }]);
  });

  it.each(['insertLineBreak', 'insertParagraph'])('sends other text that arrives with %s as Pasted', (inputType) => {
    typeText('a');
    typeOn(inputType, 'a\nSECRET', null);

    expect(sent()).toEqual([
      { kind: 'Speech', text: 'a' },
      { kind: 'Pasted', text: '\nSECRET' },
    ]);
  });

  it.each(['insertCompositionText', 'insertFromComposition'])('sends %s with matching data as Speech', (inputType) => {
    typeOn(inputType, 'こん', 'こん');

    expect(sent()).toEqual([{ kind: 'Speech', text: 'こん' }]);
  });

  it.each(['insertCompositionText', 'insertFromComposition'])('sends %s with non-matching data as Pasted', (inputType) => {
    typeOn(inputType, 'こん', 'x');

    expect(sent()).toEqual([{ kind: 'Pasted', text: 'こん' }]);
  });

  it('sends text from an input method editor without a composition event (Safari) as Speech and prevents nothing', () => {
    const events = ['deleteCompositionText', 'deleteByComposition', 'insertCompositionText', 'insertFromComposition'].map((inputType) =>
      beforeInput(inputType, null),
    );
    events.forEach((event) => field.dispatchEvent(event));
    field.value = '日本語';
    field.dispatchEvent(inputEvent('insertFromComposition', '日本語'));

    expect(events.map((event) => event.defaultPrevented)).toEqual([false, false, false, false]);
    expect(sent()).toEqual([{ kind: 'Speech', text: '日本語' }]);
  });

  it.each([
    ['insertFromPaste', 0, 0],
    ['insertFromDrop', 3, 8],
    ['insertReplacementText', 3, 8],
  ])('only cancels a beforeinput of type %s without text (selection %i-%i): nothing changes', (inputType, start, end) => {
    typeText('My words here');
    field.setSelectionRange(start, end);
    const event = beforeInput(inputType, null);
    field.dispatchEvent(event);

    expect(event.defaultPrevented).toBe(true);
    expect(fixture.componentInstance.segments()).toEqual([]);
    expect(fixture.componentInstance.draft()).toBe('My words here');
    expect(field.value).toBe('My words here');
    expect(field.selectionStart).toBe(start);
    expect(field.selectionEnd).toBe(end);
  });

  it('fails closed on text that arrives without a typed beforeinput: Speech for the typed part, Pasted for the rest', () => {
    typeText('My words ');
    field.value = 'My words Autofilled';
    field.dispatchEvent(new Event('input'));

    expect(sent()).toEqual([
      { kind: 'Speech', text: 'My words ' },
      { kind: 'Pasted', text: 'Autofilled' },
    ]);
  });

  it('inserts a raw dictation (correction skipped) into the draft and sends it as Speech', () => {
    dictate('Please call Anna', SpeechCorrectionOutcome.SKIPPED);

    expect(fixture.componentInstance.draft()).toBe('Please call Anna');
    expect(field.value).toBe('Please call Anna');
    expect(sent()).toEqual([{ kind: 'Speech', text: 'Please call Anna' }]);
  });

  it('sends a dictation the AI corrected as Speech too, because the owner sees and corrects it before sending', () => {
    dictate('Please call Anna.', SpeechCorrectionOutcome.CORRECTED);

    expect(fixture.componentInstance.draft()).toBe('Please call Anna.');
    expect(sent()).toEqual([{ kind: 'Speech', text: 'Please call Anna.' }]);
  });

  it('never lets a dictation announcement cover a different text written in the same turn: the prefill stays Pasted', () => {
    const speech = fixture.debugElement.injector.get(SpeechInputController);
    speech.transcripts.next({ text: 'Please call Anna', beforeCleanup: null, correction: SpeechCorrectionOutcome.SKIPPED });
    fixture.componentInstance.draft.set('Prefilled');
    TestBed.tick();
    fixture.detectChanges();

    expect(sent()).toEqual([{ kind: 'Pasted', text: 'Prefilled' }]);
  });

  it('keeps the order of typed, pasted and typed text: Speech, Pasted, Speech', () => {
    typeText('Summarise this: ');
    caretAtEnd();
    field.dispatchEvent(pasteEvent('Quarterly figures'));
    typeText('Thanks');

    expect(sent()).toEqual([
      { kind: 'Speech', text: 'Summarise this: ' },
      { kind: 'Pasted', text: 'Quarterly figures' },
      { kind: 'Speech', text: 'Thanks' },
    ]);
  });

  it('keeps edits the owner makes by hand in dictated text as Speech', () => {
    dictate('Please call Anna', SpeechCorrectionOutcome.SKIPPED);
    typeOn('insertText', 'Please call Anna now', ' now');
    typeOn('deleteContentBackward', 'Please call Anna no', null);

    expect(sent()).toEqual([{ kind: 'Speech', text: 'Please call Anna no' }]);
  });

  it('sends dictated text that stands next to a paste as Speech and the paste as Pasted', () => {
    dictate('Please read', SpeechCorrectionOutcome.SKIPPED);
    caretAtEnd();
    field.dispatchEvent(pasteEvent('SECRET'));

    expect(sent()).toEqual([
      { kind: 'Speech', text: 'Please read' },
      { kind: 'Pasted', text: 'SECRET' },
    ]);
  });

  function emptyFieldWithoutTypedEvent(): void {
    field.value = '';
    field.dispatchEvent(inputEvent('deleteByCut', null));
    fixture.detectChanges();
  }

  it('does not bring back text the field lost through a change the directive cannot explain when the owner dictates next', () => {
    typeText('abc');
    emptyFieldWithoutTypedEvent();

    dictate('Please call Anna', SpeechCorrectionOutcome.SKIPPED);

    expect(field.value).toBe('Please call Anna');
    expect(fixture.componentInstance.draft()).toBe('Please call Anna');
    expect(sent()).toEqual([{ kind: 'Speech', text: 'Please call Anna' }]);
  });

  it('cannot send an emptied field: canSend is false and the send does nothing', () => {
    typeText('abc');
    emptyFieldWithoutTypedEvent();

    expect(fixture.componentInstance.canSend()).toBe(false);
    fixture.componentInstance.send({ text: '', runs: [] } as never);
    TestBed.inject(HttpTestingController).expectNone('/api/runs');
  });
});
