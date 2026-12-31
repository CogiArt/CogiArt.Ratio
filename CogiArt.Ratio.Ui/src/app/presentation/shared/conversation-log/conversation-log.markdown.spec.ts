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

const FORMATTED = '**An:** Muster AG\n\n- eins\n- zwei\n\n| Posten | Betrag |\n|---|---:|\n| Miete | 800 |';

const HOSTILE = [
  '<img src="https://bad.invalid/a.png" onerror="alert(1)">',
  '<script>alert(1)</script>',
  '<a href="https://bad.invalid/b">anchor</a> <iframe src="https://bad.invalid/c"></iframe>',
  '![picture](https://bad.invalid/d.png) [click](javascript:alert(1)) [site](https://bad.invalid/e)',
  '<https://bad.invalid/f> https://bad.invalid/g',
  '| <b>x</b> |\n|---|\n| [cell](data:text/html,x) |',
  '```\n<img src=x>\n```',
].join('\n\n');

describe('the formatting of the conversation', () => {
  function render(run: RunView): HTMLElement {
    TestBed.configureTestingModule({
      imports: [ConversationLogComponent, TranslateModule.forRoot()],
      providers: [provideHttpClient(), provideHttpClientTesting(), speechOutputProvider(fakeSpeechOutput()), RunConversationService],
    });
    const fixture = TestBed.createComponent(ConversationLogComponent);
    TestBed.inject(RunConversationService).append(run);
    TestBed.tick();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the Markdown of an answer of the assistant as formatting', () => {
    const answer = render(answeredRun(RUN_A, 1, FORMATTED)).querySelector('.ratio-message-assistant')!;

    expect(answer.querySelector('strong')?.textContent).toBe('An:');
    expect(Array.from(answer.querySelectorAll('li')).map((item) => item.textContent)).toEqual(['eins', 'zwei']);
    expect(Array.from(answer.querySelectorAll('td')).map((cell) => cell.textContent)).toEqual(['Miete', '800']);
    expect(answer.textContent).not.toContain('**');
  });

  it('shows formulas, signs, item numbers and the address of a link as written', () => {
    const answer = render(answeredRun(RUN_A, 1, '5*3*2\n\n- 500 CHF\n\n3. drei\n7. sieben\n\n[Portal](https://muster.invalid)')).querySelector('.ratio-message-assistant kc-markdown')!;

    expect(Array.from(answer.querySelectorAll('p, li')).map((node) => node.textContent)).toEqual([
      '5*3*2',
      '- 500 CHF',
      '3. drei',
      '7. sieben',
      'Portal (https://muster.invalid)',
    ]);
  });

  it('leaves the text of the owner as written, pasted segments too', () => {
    const run: RunView = {
      ...answeredRun(RUN_A, 1),
      messages: [
        { role: 'Owner', text: '**typed**', segments: [] },
        { role: 'Owner', text: '', segments: [{ kind: 'Pasted', text: '- **pasted**' }] },
      ],
      messageCount: 2,
    };

    const element = render(run);

    expect(Array.from(element.querySelectorAll('.ratio-message-text')).map((node) => node.textContent)).toEqual(['**typed**', '- **pasted**']);
    expect(element.querySelector('.ratio-message strong, .ratio-message li, kc-markdown')).toBeNull();
  });

  it('turns nothing in an answer into a link, a picture, a script or other markup', () => {
    const answer = render(answeredRun(RUN_A, 1, HOSTILE)).querySelector('.ratio-message-assistant')!;

    expect(answer.querySelector('a, img, script, iframe, b, object, embed, form, [href], [src], [srcset], [onerror], [style*="url"]')).toBeNull();
    expect(answer.textContent).toContain('<script>alert(1)</script>');
    expect(answer.textContent).toContain('<img src="https://bad.invalid/a.png" onerror="alert(1)">');
    expect(answer.textContent).toContain('click (javascript:alert(1))');
  });
});
