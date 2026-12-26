// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KcPageHoldService } from '@cogiart/common/core';
import { SpeechCorrectionOutcome, SpeechInputController } from '@cogiart/common/speech';
import { beforeInput, inputEvent, pasteEvent } from '../../../testing/input-events.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { RequestSegment } from '../../../domain/models/runs/request-segment.interface';
import { RequestComposerComponent } from './request-composer.component';

const SEND_BUTTON = '.kc-bar-send';

describe('RequestComposerComponent on its own: segments out, draft kept, locks in', () => {
  let fixture: ComponentFixture<RequestComposerComponent>;
  let element: HTMLElement;
  let field: HTMLTextAreaElement;
  let submitted: RequestSegment[][];
  let stops: number;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [RequestComposerComponent], providers: ratioTestProviders() });
    fixture = TestBed.createComponent(RequestComposerComponent);
    submitted = [];
    stops = 0;
    fixture.componentInstance.submitted.subscribe((segments) => submitted.push(segments));
    fixture.componentInstance.stopRequested.subscribe(() => (stops += 1));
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
    fixture.detectChanges();
  }

  function press(): void {
    (element.querySelector(SEND_BUTTON) as HTMLButtonElement).click();
  }

  function paste(text: string): void {
    field.dispatchEvent(pasteEvent(text));
    fixture.detectChanges();
  }

  it('does nothing for a command of the bar it does not know', () => {
    let settings = 0;
    fixture.componentInstance.settingsRequested.subscribe(() => (settings += 1));

    fixture.componentInstance.run({ kind: 'button', key: 'nothing-known' });
    expect(settings).toBe(0);
    fixture.componentInstance.run({ kind: 'button', key: 'settings' });
    expect(settings).toBe(1);
  });

  it.each(['busy', 'working'])('keeps the page from loading a new version by itself while it is %s', (state) => {
    const holds = TestBed.inject(KcPageHoldService);
    TestBed.inject(HttpTestingController).match('/api/speech/status').forEach((request) => request.flush(null, { status: 503, statusText: 'off' }));
    expect(holds.held()).toBe(false);

    fixture.componentRef.setInput(state, true);
    expect(holds.held()).toBe(true);

    fixture.destroy();
    expect(holds.held()).toBe(false);
  });

  it.each(['starting', 'recording', 'sending'])('keeps the page from loading a new version by itself while the microphone is %s', (phase) => {
    TestBed.inject(HttpTestingController).match('/api/speech/status').forEach((request) => request.flush(null, { status: 503, statusText: 'off' }));
    const speech = fixture.debugElement.injector.get(SpeechInputController);
    Object.defineProperty(speech, 'phase', { value: () => phase });

    expect(TestBed.inject(KcPageHoldService).held()).toBe(true);
  });

  it('keeps the hints out of the row of the field: below it in a browser, in the row of a hosted bar', () => {
    const hint = () => element.querySelector('#ratio-chat-decide-first');
    fixture.componentRef.setInput('waiting', true);
    fixture.detectChanges();

    expect(hint()).not.toBeNull();
    expect(hint()?.closest('.kc-bar-row')).toBeNull();

    fixture.componentRef.setInput('shellControls', true);
    fixture.detectChanges();

    expect(hint()?.closest('.kc-bar-row')).not.toBeNull();
  });

  it('counts the further rows of a hosted bar beside the list', () => {
    const count = () => element.querySelector('.kc-bar-items-more');
    fixture.componentRef.setInput('shellControls', true);
    typeText('Summarise this: ');
    paste('PASTED');

    expect(count()?.querySelector('[aria-hidden="true"]')?.textContent?.trim()).toBe('+1');
    expect(count()?.querySelector('.sr-only')?.textContent?.trim()).toBe('ratio.chat.more-rows');

    fixture.componentInstance.removeSegment(0);
    fixture.detectChanges();

    expect(count()).toBeNull();
  });

  it('shows no count of rows in a plain browser', () => {
    typeText('Summarise this: ');
    paste('PASTED');

    expect(element.querySelector('.kc-bar-items-more')).toBeNull();
  });

  it('brings a newly pasted block into view', () => {
    const scrolled: number[] = [];
    Object.defineProperty(HTMLOListElement.prototype, 'scrollHeight', { configurable: true, get: () => 123 });
    Object.defineProperty(HTMLOListElement.prototype, 'scrollTop', { configurable: true, get: () => 0, set: (top: number) => scrolled.push(top) });
    try {
      fixture.componentRef.setInput('shellControls', true);
      typeText('Summarise this: ');
      paste('PASTED');
      TestBed.tick();

      expect(scrolled).toEqual([123]);
    } finally {
      Reflect.deleteProperty(HTMLOListElement.prototype, 'scrollHeight');
      Reflect.deleteProperty(HTMLOListElement.prototype, 'scrollTop');
    }
  });

  it('leaves the scroll position of the list alone in a plain browser', () => {
    const scrolled: number[] = [];
    Object.defineProperty(HTMLOListElement.prototype, 'scrollTop', { configurable: true, get: () => 0, set: (top: number) => scrolled.push(top) });
    try {
      typeText('Summarise this: ');
      paste('PASTED');
      TestBed.tick();

      expect(scrolled).toEqual([]);
    } finally {
      Reflect.deleteProperty(HTMLOListElement.prototype, 'scrollTop');
    }
  });

  it('emits typed text as Speech and keeps the draft until the page clears it', () => {
    typeText('Typed');
    press();

    expect(submitted).toEqual([[{ kind: 'Speech', text: 'Typed' }]]);
    expect(fixture.componentInstance.draft()).toBe('Typed');

    fixture.componentInstance.clear();
    fixture.detectChanges();

    expect(fixture.componentInstance.draft()).toBe('');
    expect(field.value).toBe('');
  });

  it('emits dictated text as Speech and pasted text as Pasted, in order', () => {
    fixture.componentInstance.speech.transcripts.next({ text: 'spoken ', beforeCleanup: null, correction: SpeechCorrectionOutcome.SKIPPED });
    TestBed.tick();
    fixture.detectChanges();
    field.setSelectionRange(field.value.length, field.value.length);
    field.dispatchEvent(pasteEvent('PASTED'));
    fixture.detectChanges();
    press();

    expect(submitted).toEqual([
      [
        { kind: 'Speech', text: 'spoken ' },
        { kind: 'Pasted', text: 'PASTED' },
      ],
    ]);
  });

  it('emits nothing and stays locked while a lock input is set, whatever is written', () => {
    typeText('Draft');
    for (const lock of ['busy', 'working', 'waiting'] as const) {
      fixture.componentRef.setInput(lock, true);
      fixture.detectChanges();

      expect(fixture.componentInstance.canSend()).toBe(false);
      expect(field.disabled).toBe(true);
      fixture.componentInstance.send({ text: 'Draft', runs: [] } as never);
      expect(submitted).toEqual([]);

      fixture.componentRef.setInput(lock, false);
      fixture.detectChanges();
    }

    expect(fixture.componentInstance.canSend()).toBe(true);
  });

  it('shows the status inputs and passes the stop button of the frame on', () => {
    fixture.componentRef.setInput('working', true);
    fixture.componentRef.setInput('activityKey', 'ratio.chat.working');
    fixture.componentRef.setInput('errorKey', 'ratio.chat.error.failed');
    fixture.detectChanges();

    expect(element.querySelector('#ratio-chat-working')?.textContent).toContain('ratio.chat.working');
    expect(element.querySelector('#ratio-chat-error')?.textContent).toContain('ratio.chat.error.failed');
    (element.querySelector('.kc-bar-stop') as HTMLButtonElement).click();
    expect(stops).toBe(1);
  });

  it('shows the decide-first hint only while a card waits', () => {
    expect(element.querySelector('#ratio-chat-decide-first')).toBeNull();
    fixture.componentRef.setInput('waiting', true);
    fixture.detectChanges();

    expect(element.querySelector('#ratio-chat-decide-first')).not.toBeNull();
  });
});
