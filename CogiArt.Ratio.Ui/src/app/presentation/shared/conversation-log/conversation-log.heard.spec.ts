// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { RunView } from '../../../domain/models/runs/run-view.interface';
import { fakeSpeechOutput, speechOutputProvider } from '../../../testing/fake-speech-output.testing';
import { answeredRun, RUN_A } from '../../../testing/run-fixtures.testing';
import { ConversationLogComponent } from './conversation-log.component';

describe('a heard message in the conversation', () => {
  function render(segments: RunView['messages'][number]['segments']) {
    TestBed.configureTestingModule({
      imports: [ConversationLogComponent, TranslateModule.forRoot()],
      providers: [provideHttpClient(), provideHttpClientTesting(), speechOutputProvider(fakeSpeechOutput()), RunConversationService],
    });
    const fixture = TestBed.createComponent(ConversationLogComponent);
    TestBed.inject(RunConversationService).append({ ...answeredRun(RUN_A, 1), messages: [{ role: 'Owner', text: 'Was steht an?', segments }] });
    TestBed.tick();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the owner line with a microphone sign and a label, not as pasted text', () => {
    const element = render([{ kind: 'Pasted', text: 'Was steht an?', heard: true }]);

    expect(element.querySelector('.ratio-message-heard fa-icon')).not.toBeNull();
    expect(element.querySelector('.ratio-message-heard')?.textContent).toContain('ratio.chat.heard-label');
    expect(element.textContent).toContain('Was steht an?');
    expect(element.querySelector('.ratio-message-pasted')).toBeNull();
  });

  it('keeps pasted text without the mark as the marked block', () => {
    const element = render([{ kind: 'Pasted', text: 'copied' }]);

    expect(element.querySelector('.ratio-message-pasted')).not.toBeNull();
    expect(element.querySelector('.ratio-message-heard')).toBeNull();
  });
});
