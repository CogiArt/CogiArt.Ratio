// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { cardsMoved } from '../../../application/runs/card-positions.helper';
import { CallLineKind } from '../../../domain/constants/run.constants';
import { fakeSpeechOutput, speechOutputProvider } from '../../../testing/fake-speech-output.testing';
import { answeredRun, CARD_A, RUN_A, waitingRun } from '../../../testing/run-fixtures.testing';
import { ConversationLogComponent } from './conversation-log.component';

describe('the lines about calls in the conversation', () => {
  function render() {
    TestBed.configureTestingModule({
      imports: [ConversationLogComponent, TranslateModule.forRoot()],
      providers: [provideHttpClient(), provideHttpClientTesting(), speechOutputProvider(fakeSpeechOutput()), RunConversationService],
    });
    const fixture = TestBed.createComponent(ConversationLogComponent);
    const conversation = TestBed.inject(RunConversationService);
    const element = fixture.nativeElement as HTMLElement;
    const show = () => {
      TestBed.tick();
      fixture.detectChanges();
    };
    return { conversation, element, show };
  }

  it('shows each line below the message it came after, a failed one marked', () => {
    const { conversation, element, show } = render();
    conversation.append({
      ...answeredRun(RUN_A, 1),
      messages: [
        { role: 'Owner', text: 'question', segments: [] },
        { role: 'Assistant', text: 'answer', segments: [] },
      ],
      messageCount: 2,
      calls: [
        { kind: 'Looked', app: 'Auditus', afterMessage: 1 },
        { kind: 'NoAnswer', app: 'Dictor', afterMessage: 1 },
      ],
    });
    show();

    const shown = Array.from(element.querySelectorAll('.ratio-message-text, .ratio-call-line')).map((node) => node.textContent?.trim());
    expect(shown).toEqual(['question', 'ratio.call-line.looked', 'ratio.call-line.no-answer', 'answer']);
    expect(element.querySelectorAll('.ratio-call-line-failed').length).toBe(1);
  });

  it('names the source of the weather and does not mark the line as failed', () => {
    const { conversation, element, show } = render();
    conversation.append({
      ...answeredRun(RUN_A, 1),
      messages: [{ role: 'Owner', text: 'question', segments: [] }],
      messageCount: 1,
      calls: [{ kind: 'WeatherLooked', app: 'Visus', afterMessage: 1 }],
    });
    show();

    expect(element.querySelector('.ratio-call-line')?.textContent?.trim()).toBe('ratio.call-line.weather-looked');
    expect(element.querySelector('.ratio-call-line-failed')).toBeNull();
  });

  it('says when entries of a list are missing and leaves out a kind it does not know', () => {
    const { conversation, element, show } = render();
    conversation.append({
      ...answeredRun(RUN_A, 1),
      messages: [{ role: 'Owner', text: 'question', segments: [] }],
      messageCount: 1,
      calls: [
        { kind: 'PartlyWithheld', app: 'Dictor', afterMessage: 1 },
        { kind: 'KindOfALaterVersion' as CallLineKind, app: 'Dictor', afterMessage: 1 },
      ],
    });
    show();

    const lines = Array.from(element.querySelectorAll('.ratio-call-line')).map((node) => node.textContent?.trim());
    expect(lines).toEqual(['ratio.call-line.partly-withheld']);
    expect(element.querySelectorAll('.ratio-call-line-failed').length).toBe(1);
  });

  it('counts a line that appears or vanishes above a card as moving it', () => {
    const waiting = waitingRun(RUN_A, 1, CARD_A);
    const withLine = { ...waiting, calls: [{ kind: 'Looked' as const, app: 'Dictor', afterMessage: 1 }] };

    expect(cardsMoved([waiting], [withLine])).toBe(true);
    expect(cardsMoved([withLine], [waiting])).toBe(true);
    expect(cardsMoved([withLine], [withLine])).toBe(false);
  });

});
