// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { answeredRun, CARD_A, CARD_B, RUN_A, RUN_B, waitingRun } from '../../../testing/run-fixtures.testing';
import { ConversationLogComponent } from './conversation-log.component';

const HEIGHT = 500;

describe('the scrolling of the conversation', () => {
  function render() {
    TestBed.configureTestingModule({
      imports: [ConversationLogComponent, TranslateModule.forRoot()],
      providers: [provideHttpClient(), provideHttpClientTesting(), RunConversationService],
    });
    const fixture = TestBed.createComponent(ConversationLogComponent);
    const conversation = TestBed.inject(RunConversationService);
    const log = (fixture.nativeElement as HTMLElement).querySelector('#ratio-chat-log') as HTMLElement;
    Object.defineProperty(log, 'scrollHeight', { value: HEIGHT, configurable: true });
    const show = () => {
      TestBed.tick();
      fixture.detectChanges();
    };
    return { conversation, log, show };
  }

  it('follows new content while no card is shown', () => {
    const { conversation, log, show } = render();

    conversation.append(answeredRun(RUN_A, 1));
    show();

    expect(log.scrollTop).toBe(HEIGHT);
  });

  it('brings the first card into view and then stays where the owner is aiming', () => {
    const { conversation, log, show } = render();
    conversation.append(waitingRun(RUN_A, 1, CARD_A));
    show();
    expect(log.scrollTop).toBe(HEIGHT);
    log.scrollTop = 100;

    conversation.append(waitingRun(RUN_B, 2, CARD_B));
    show();

    expect(log.scrollTop).toBe(100);
  });
});
