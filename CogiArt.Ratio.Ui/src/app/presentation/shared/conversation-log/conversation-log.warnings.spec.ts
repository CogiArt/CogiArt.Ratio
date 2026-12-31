// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import de from '../../../../i18n/de.json';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { ConfirmationPlain } from '../../../domain/models/runs/confirmation-plain.interface';
import { fakeSpeechOutput, speechOutputProvider } from '../../../testing/fake-speech-output.testing';
import { answeredRun, CARD_A, RUN_A, waitingRun } from '../../../testing/run-fixtures.testing';
import { officialWarning, warningLine } from '../../../testing/warning-fixtures.testing';
import { ConversationLogComponent } from './conversation-log.component';

const PLAIN: ConfirmationPlain = { template: 'VisusWarnings', text: '', form: null, orderId: null };

describe('the official warnings in the conversation', () => {
  function render(frame?: { ownAddress?: string }) {
    TestBed.configureTestingModule({
      imports: [ConversationLogComponent, TranslateModule.forRoot()],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        speechOutputProvider(fakeSpeechOutput()),
        provideRouter([]),
        RunConversationService,
        ...(frame ? [{ provide: KC_FRAME_OUTSIDE, useValue: frame }] : []),
      ],
    });
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('de', de);
    translate.use('de');
    const fixture = TestBed.createComponent(ConversationLogComponent);
    const conversation = TestBed.inject(RunConversationService);
    const element = fixture.nativeElement as HTMLElement;
    const show = () => {
      TestBed.tick();
      fixture.detectChanges();
    };
    return { conversation, element, show };
  }

  const order = (element: HTMLElement): string[] =>
    [...element.querySelectorAll('.ratio-message, .ratio-call-line, ratio-official-warnings')].map((node) =>
      node.matches('ratio-official-warnings') ? 'warnings' : node.matches('.ratio-call-line') ? 'line' : node.classList.contains('ratio-message-owner') ? 'owner' : 'ratio',
    );

  it.each([
    [1, ['owner', 'line', 'warnings', 'ratio']],
    [2, ['owner', 'ratio', 'line', 'warnings', 'ratio']],
  ])('puts the line and the official words above the answer (%i messages before it)', (before, expected) => {
    const { conversation, element, show } = render();
    const messages = [
      { role: 'Owner' as const, text: 'question', segments: [] },
      ...(before === 2 ? [{ role: 'Assistant' as const, text: 'I look.', segments: [] }] : []),
      { role: 'Assistant' as const, text: 'See above.', segments: [] },
    ];
    conversation.append({
      ...answeredRun(RUN_A, 1),
      messages,
      messageCount: messages.length,
      calls: [warningLine('WarningsFound', [officialWarning()], before)],
    });
    show();

    expect(order(element)).toEqual(expected);
    expect(element.querySelector('.ratio-call-line')?.textContent?.trim()).toBe(
      'Für deinen Ort in Visus liegt 1 Warnung vor (Stand 30.12., 19:11). Der amtliche Text steht hier.',
    );
    expect(element.querySelector('.ratio-call-line-failed')).toBeNull();
  });

  it.each([
    ['WarningsNone' as const, [], 'Keine Warnung für deinen Ort in dieser Quelle (Stand 30.12., 19:11). Das heisst nicht, dass keine Gefahr besteht.', false],
    ['WarningsFailed' as const, null, de['ratio.call-line.warnings-failed'], true],
    ['WarningsLoading' as const, null, de['ratio.call-line.warnings-loading'], true],
    ['WarningsNoPlace' as const, null, de['ratio.call-line.warnings-no-place'], true],
  ])('says the fixed sentence for %s', (kind, warnings, sentence, failed) => {
    const { conversation, element, show } = render();
    conversation.append({ ...answeredRun(RUN_A, 1), messages: [{ role: 'Owner', text: 'q', segments: [] }], messageCount: 1, calls: [warningLine(kind, warnings)] });
    show();

    expect(element.querySelector('.ratio-call-line')?.textContent?.trim()).toBe(sentence);
    expect(element.querySelector('.ratio-call-line-failed') !== null).toBe(failed);
  });

  const warningCard = (reason: string) => {
    const run = waitingRun(RUN_A, 1, CARD_A);
    return { ...run, pending: [{ ...run.pending[0], reads: true, reason, plain: PLAIN }] };
  };

  it('never says on this card that foreign text could be passed on, but does so for the raw call', () => {
    const { conversation, element, show } = render();
    conversation.append(warningCard('ForeignContentOutward'));
    show();

    expect(element.querySelector('.ratio-confirm-reason')).toBeNull();
    TestBed.resetTestingModule();
    const raw = render();
    const run = warningCard('ForeignContentOutward');
    raw.conversation.append({ ...run, pending: [{ ...run.pending[0], plain: null }] });
    raw.show();

    expect(raw.element.querySelector('.ratio-confirm-reason')).not.toBeNull();
  });

  it.each([
    [undefined, '/settings?section=mcp-client', null],
    [{ ownAddress: 'https://ratio.example.invalid' }, 'https://ratio.example.invalid/settings?section=mcp-client', '_blank'],
    [{}, null, null],
  ])('leads from the hint to the tools on Ratio’s own page (frame %o)', (frame, href, target) => {
    const { conversation, element, show } = render(frame);
    conversation.append(warningCard('ToolPolicy'));
    show();

    const link = element.querySelector('.ratio-confirm-hint a');
    expect(link?.getAttribute('href') ?? null).toBe(href);
    expect(link?.getAttribute('target') ?? null).toBe(target);
    expect(element.querySelector('.ratio-confirm-hint')?.textContent).toContain(de['ratio.confirm.plain.visus-warnings.hint']);
  });

  it('asks its own question without content box, author line or form, answered with yes or cancel', () => {
    const { conversation, element, show } = render();
    const run = waitingRun(RUN_A, 1, CARD_A);
    const sources = [{ app: 'Auditus', name: 'mail' }];
    conversation.append({ ...run, pending: [{ ...run.pending[0], reads: true, plain: PLAIN, sources: { sources, more: 0 } as never }] });
    show();

    const card = element.querySelector('.ratio-confirm-card') as HTMLElement;
    expect(card.querySelector('.ratio-confirm-title')?.textContent?.trim()).toBe(de['ratio.confirm.plain.visus-warnings.what']);
    expect(card.querySelector('.ratio-confirm-effect')?.textContent?.trim()).toBe(de['ratio.confirm.plain.visus-warnings.effect']);
    expect(card.querySelector('.ratio-confirm-hint')?.textContent).toContain(de['ratio.confirm.plain.visus-warnings.hint']);
    expect(card.querySelector('.ratio-confirm-content, .ratio-confirm-foreign, .ratio-confirm-values, ratio-card-sources')).toBeNull();
    expect(card.querySelector('.ratio-confirm-approve')?.textContent?.trim()).toBe(de['ratio.confirm.search-approve']);
    expect(card.querySelector('.ratio-confirm-decline')?.textContent?.trim()).toBe(de['ratio.confirm.search-decline']);
  });
});
