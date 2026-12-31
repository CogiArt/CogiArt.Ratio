// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { TranslateModule } from '@ngx-translate/core';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { RunView } from '../../../domain/models/runs/run-view.interface';
import { fakeSpeechOutput, speechOutputProvider } from '../../../testing/fake-speech-output.testing';
import { answeredRun, RUN_A, RUN_B, workingRun } from '../../../testing/run-fixtures.testing';
import { ConversationLogComponent } from './conversation-log.component';

const offered = (run: RunView): RunView => ({ ...run, conversationId: RUN_A, aboutMeOffered: true });

describe('the card for About me below the conversation', () => {
  function render(...runs: RunView[]) {
    TestBed.configureTestingModule({
      imports: [ConversationLogComponent, TranslateModule.forRoot()],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        speechOutputProvider(fakeSpeechOutput()),
        RunConversationService,
        { provide: KC_FRAME_OUTSIDE, useValue: { suggestAboutMe: vi.fn() } },
      ],
    });
    const fixture = TestBed.createComponent(ConversationLogComponent);
    runs.forEach((run) => TestBed.inject(RunConversationService).append(run));
    fixture.detectChanges();
    return (fixture.nativeElement as HTMLElement).querySelectorAll('#ratio-about-me-offer-open').length;
  }

  it('is there once, however many runs said yes before', () => {
    expect(render(offered(answeredRun(RUN_A, 1)), offered(answeredRun(RUN_B, 2)))).toBe(1);
  });

  it('follows the newest run alone', () => {
    expect(render(offered(answeredRun(RUN_A, 1)), answeredRun(RUN_B, 2))).toBe(0);
  });

  it('is not there while something works', () => {
    expect(render(offered(workingRun(RUN_A, 1)))).toBe(0);
  });
});
