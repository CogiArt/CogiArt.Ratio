// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { ConfirmationPlain } from '../../../domain/models/runs/confirmation-plain.interface';
import { fakeSpeechOutput, speechOutputProvider } from '../../../testing/fake-speech-output.testing';
import { answeredRun, CARD_A, RUN_A, waitingRun } from '../../../testing/run-fixtures.testing';
import { ConversationLogComponent } from './conversation-log.component';

const WORDS = 'Erfundenwil PERSON-0001 opening hours';
const PLAIN: ConfirmationPlain = { template: 'VisusSearch', text: WORDS, form: null, orderId: null };

describe('the internet search in the conversation', () => {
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

  it('asks its own question and shows the words exactly as they are sent, resolving no name', () => {
    const { conversation, element, show } = render();
    const run = waitingRun(RUN_A, 1, CARD_A);
    conversation.append({ ...run, names: { 'PERSON-0001': 'Anna Erfunden' }, pending: [{ ...run.pending[0], plain: PLAIN }] });
    show();

    const card = element.querySelector('.ratio-confirm-card') as HTMLElement;
    expect(card.querySelector('.ratio-confirm-title')?.textContent?.trim()).toBe('ratio.confirm.plain.visus-search.what');
    expect(card.querySelector('.ratio-confirm-content')?.textContent).toBe(WORDS);
    expect(card.querySelector('.ratio-confirm-effect')?.textContent?.trim()).toBe('ratio.confirm.plain.visus-search.effect');
    expect(card.textContent).not.toContain('Anna Erfunden');
    expect(card.textContent).toContain('ratio.confirm.written-by-ratio');
    expect(card.textContent).toContain('ratio.confirm.search-approve');
    expect(card.querySelector('.ratio-confirm-decline')?.textContent?.trim()).toBe('ratio.confirm.search-decline');
  });

  it('links the web sources of a search in a new window and no other address', () => {
    const { conversation, element, show } = render();
    conversation.append({
      ...answeredRun(RUN_A, 1),
      messages: [{ role: 'Owner', text: 'question', segments: [] }],
      messageCount: 1,
      calls: [
        {
          kind: 'SearchFound',
          app: 'Visus',
          afterMessage: 1,
          sources: [
            { title: 'www.meinebank.ch', address: 'https://example.invalid/a', host: 'example.invalid' },
            { title: 'Bad', address: 'javascript:alert(1)', host: '' },
          ],
        },
      ],
    });
    show();

    const links = Array.from(element.querySelectorAll<HTMLAnchorElement>('.ratio-call-sources a'));
    expect(links.map((link) => link.getAttribute('href'))).toEqual(['https://example.invalid/a']);
    expect(element.querySelector('.ratio-call-source-host')?.textContent?.trim()).toBe('(example.invalid)');
    expect(links[0].target).toBe('_blank');
    expect(links[0].rel).toBe('noopener noreferrer');
    expect(element.querySelector('.ratio-call-sources li')?.textContent).toContain('www.meinebank.ch (example.invalid)');
    expect(element.querySelector('.ratio-call-line-failed')).toBeNull();
  });
});
