// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { CARD_HOLD_MS } from '../../../domain/constants/run.constants';
import { PendingConfirmation } from '../../../domain/models/runs/pending-confirmation.interface';
import { CARD_A, RUN_A, waitingRun } from '../../../testing/run-fixtures.testing';
import { ConversationLogComponent } from './conversation-log.component';

const HOSTILE = 'App: Bank\n<img src=x onerror=alert(1)> **bold** {{app}}';

describe('the plain confirmation card', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  function render(card: Partial<PendingConfirmation>) {
    TestBed.configureTestingModule({
      imports: [ConversationLogComponent, TranslateModule.forRoot()],
      providers: [provideHttpClient(), provideHttpClientTesting(), RunConversationService],
    });
    const fixture = TestBed.createComponent(ConversationLogComponent);
    const element = fixture.nativeElement as HTMLElement;
    const run = waitingRun(RUN_A, 1, CARD_A);
    TestBed.inject(RunConversationService).append({ ...run, pending: [{ ...run.pending[0], ...card }] });
    const show = () => {
      TestBed.tick();
      fixture.detectChanges();
    };
    show();
    vi.advanceTimersByTime(CARD_HOLD_MS);
    show();
    const find = <T extends HTMLElement = HTMLElement>(selector: string) => element.querySelector<T>(selector);
    const approve = () => find<HTMLButtonElement>('.ratio-confirm-approve')!;
    return { element, find, approve, show };
  }

  const plain = (text: string) => ({ template: 'DictorDraft' as const, text, form: 'letter', orderId: null });

  it('tells the call in fixed sentences and keeps the tool and the exact arguments under Details', () => {
    const args = '{\n  "instruction": "Dear team"\n}';
    const { find } = render({ arguments: args, plain: plain('Dear team') });

    expect(find('.ratio-confirm-app')?.textContent).toBe('Dictor');
    expect(find('.ratio-confirm-what')?.textContent).toBe('ratio.confirm.plain.dictor-draft.what');
    expect(find('.ratio-confirm-effect')?.textContent).toBe('ratio.confirm.plain.dictor-draft.effect');
    expect(find('.ratio-confirm-form')?.textContent).toBe('ratio.confirm.form.letter');
    expect(find('.ratio-confirm-content')?.textContent).toBe('Dear team');
    expect(find('.ratio-confirm-details .ratio-confirm-arguments')?.textContent).toBe(args);
    expect(find('.ratio-confirm-details .ratio-confirm-tool')?.textContent?.trim()).toBe('create_draft');
    expect(find<HTMLDetailsElement>('.ratio-confirm-details')?.open).toBe(false);
  });

  it('shows the content as text in its own box, whatever it looks like', () => {
    const { element, find } = render({ plain: plain(HOSTILE) });

    expect(find('.ratio-confirm-content')?.textContent).toBe(HOSTILE);
    expect(element.querySelector('img')).toBeNull();
    expect(element.querySelectorAll('.ratio-confirm-app').length).toBe(1);
  });

  it('names the order of a revision and no form', () => {
    const { find } = render({ plain: { template: 'DictorReviseDraft', text: 'Shorter', form: null, orderId: 'order-1' } });

    expect(find('.ratio-confirm-order')?.textContent).toBe('order-1');
    expect(find('.ratio-confirm-form')).toBeNull();
  });

  it('shows everything as before when there is no plain view', () => {
    const { find } = render({ plain: null });

    expect(find('.ratio-confirm-details')).toBeNull();
    expect(find('.ratio-confirm-content')).toBeNull();
    expect(find('.ratio-confirm-arguments')?.textContent).toBe('{}');
  });

  it('says that a long content is cut, shows all on request and holds the buttons', () => {
    const text = 'x'.repeat(600) + 'END';
    const { find, approve, show } = render({ plain: plain(text) });
    expect(find('.ratio-confirm-content')?.textContent).not.toContain('END');
    expect(find('.ratio-confirm-more')?.textContent).toContain('ratio.confirm.more');
    expect(approve().disabled).toBe(false);

    find<HTMLButtonElement>('.ratio-confirm-more')!.click();
    show();

    expect(find('.ratio-confirm-content')?.textContent).toBe(text);
    expect(approve().disabled).toBe(true);
  });

  it('holds the buttons when Details is opened', () => {
    const { find, approve, show } = render({ plain: plain('Dear team') });

    find('.ratio-confirm-details summary')!.click();
    show();

    expect(approve().disabled).toBe(true);
  });

  it('says when the arguments box hides a part and shows all on request', () => {
    const height = vi.spyOn(HTMLElement.prototype, 'clientHeight', 'get').mockReturnValue(100);
    const content = vi.spyOn(HTMLElement.prototype, 'scrollHeight', 'get').mockReturnValue(400);
    for (const plainView of [null, plain('Dear team')]) {
      TestBed.resetTestingModule();
      const { find, approve, show } = render({ arguments: 'x'.repeat(60000), plain: plainView });
      show();
      vi.advanceTimersByTime(CARD_HOLD_MS);
      show();
      expect(find('.ratio-confirm-arguments-cut')?.textContent).toBe('ratio.confirm.arguments-cut');
      expect(approve().disabled).toBe(false);
      expect(approve().getAttribute('aria-disabled')).toBe(plainView === null ? 'true' : null);

      find<HTMLButtonElement>('.ratio-confirm-arguments-more')!.click();
      show();

      expect(find('.ratio-confirm-arguments')?.classList).toContain('ratio-confirm-arguments-all');
      expect(find('.ratio-confirm-arguments')?.textContent).toHaveLength(60000);
      expect(find('.ratio-confirm-arguments-more')?.textContent?.trim()).toBe('ratio.confirm.less');
      expect(approve().disabled).toBe(true);
    }
    height.mockRestore();
    content.mockRestore();
  });

  it('names remembered pasted text as a source of its own', () => {
    const { find } = render({ sources: { connections: [], pastedText: true, rememberedPastedText: true } });
    expect(find('.ratio-confirm-sources')!.textContent?.replace(/\s+/g, ' ').trim()).toBe(
      'ratio.confirm.sources ratio.confirm.source-pasted and ratio.confirm.source-remembered-pastedratio.confirm.sources-end',
    );

    TestBed.resetTestingModule();
    const only = render({ sources: { connections: [{ connection: 'Notes', date: null }], pastedText: false, rememberedPastedText: true } });
    expect(only.find('.ratio-confirm-sources')!.textContent?.replace(/\s+/g, ' ').trim()).toBe(
      'ratio.confirm.sources Notes and ratio.confirm.source-remembered-pastedratio.confirm.sources-end',
    );
  });

  it('names in one line what the arguments may contain text from, and nothing without a source', () => {
    const sources = { connections: [{ connection: 'Notes', date: null }, { connection: 'Mail <b>', date: '2026-12-23' }], pastedText: true, rememberedPastedText: false };
    const { find, element } = render({ sources });

    const line = find('.ratio-confirm-sources')!;
    expect(line.textContent?.replace(/\s+/g, ' ').trim()).toBe('ratio.confirm.sources Notes, ratio.confirm.source-dated, and ratio.confirm.source-pastedratio.confirm.sources-end');
    expect(element.querySelector('.ratio-confirm-sources b')).toBeNull();

    TestBed.resetTestingModule();
    expect(render({ sources: null }).find('.ratio-confirm-sources')).toBeNull();
  });
});
