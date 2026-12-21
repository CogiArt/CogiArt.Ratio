// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SpeechCorrectionOutcome } from '@cogiart/common/speech';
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
