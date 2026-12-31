// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { KcSessionRestrictionService } from '@cogiart/common/core';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { APPROVE, CARD_HOLD_MS, DECLINE } from '../../../domain/constants/run.constants';
import { ConfirmationPlain } from '../../../domain/models/runs/confirmation-plain.interface';
import { PendingConfirmation } from '../../../domain/models/runs/pending-confirmation.interface';
import { fakeSpeechOutput, speechOutputProvider } from '../../../testing/fake-speech-output.testing';
import { fakeArgumentsLayout } from '../../../testing/arguments-layout.testing';
import { CARD_A, RUN_A, waitingRun } from '../../../testing/run-fixtures.testing';
import { ConversationLogComponent } from './conversation-log.component';

const PLAIN: ConfirmationPlain = { template: 'DictorDraft', text: 'Dear team', form: null, orderId: null };

describe('The confirmation card in a restricted session', () => {
  let restore: () => void;
  let height: number;

  beforeEach(() => {
    vi.useFakeTimers();
    height = 100;
    restore = fakeArgumentsLayout(() => ({ height: 100, content: height }));
  });

  afterEach(() => {
    restore();
    vi.useRealTimers();
  });

  function render(restricted: boolean, card: Partial<PendingConfirmation> = {}) {
    TestBed.configureTestingModule({
      imports: [ConversationLogComponent, TranslateModule.forRoot()],
      providers: [provideHttpClient(), provideHttpClientTesting(), speechOutputProvider(fakeSpeechOutput()), RunConversationService],
    });
    const restriction = TestBed.inject(KcSessionRestrictionService);
    restriction.set(restricted);
    const fixture = TestBed.createComponent(ConversationLogComponent);
    const conversation = TestBed.inject(RunConversationService);
    const decide = vi.spyOn(conversation, 'decide').mockImplementation(() => undefined);
    const waiting = waitingRun(RUN_A, 1, CARD_A);
    const run = { ...waiting, pending: [{ ...waiting.pending[0], ...card }] };
    conversation.append(run);
    const show = () => {
      TestBed.tick();
      fixture.detectChanges();
      TestBed.tick();
      fixture.detectChanges();
    };
    const settle = () => {
      show();
      vi.advanceTimersByTime(CARD_HOLD_MS);
      show();
    };
    settle();
    const find = <T extends HTMLElement = HTMLElement>(selector: string) => (fixture.nativeElement as HTMLElement).querySelector<T>(selector);
    return { component: fixture.componentInstance, run, decide, restriction, show, settle, find };
  }

  it.each([
    ['without plain words', {}],
    ['with plain words', { plain: PLAIN }],
  ])('offers only declining on a card %s and says why', (_name, card) => {
    const { find, decide, run } = render(true, card);

    expect(find('.ratio-confirm-approve')).toBeNull();
    expect(find('.ratio-confirm-restricted')!.textContent?.trim()).toBe('ratio.confirm.restricted');
    find<HTMLButtonElement>('.ratio-confirm-decline')!.click();
    expect(decide).toHaveBeenCalledExactlyOnceWith(run, run.pending[0], DECLINE);
  });

  it('does not speak of allowing when the arguments are cut', () => {
    height = 400;
    const { find } = render(true);

    expect(find('.ratio-confirm-resting')).toBeNull();
  });

  it('passes no approval on, whoever asks', () => {
    const { component, run, decide } = render(true);

    component.allow(run, run.pending[0]);

    expect(decide).not.toHaveBeenCalled();
  });

  it('offers both in a normal session, without the sentence', () => {
    const { find, decide, run } = render(false);

    expect(find('.ratio-confirm-restricted')).toBeNull();
    expect(find('.ratio-confirm-decline')).not.toBeNull();
    find<HTMLButtonElement>('.ratio-confirm-approve')!.click();
    expect(decide).toHaveBeenCalledExactlyOnceWith(run, run.pending[0], APPROVE);
  });

  it.each([true, false])('holds the buttons when the restriction changes from %s under a waiting card', (before) => {
    const { find, restriction, show, settle } = render(before);
    expect(find<HTMLButtonElement>('.ratio-confirm-decline')!.disabled).toBe(false);

    restriction.set(!before);
    show();

    expect(find<HTMLButtonElement>('.ratio-confirm-decline')!.disabled).toBe(true);
    settle();
    expect(find<HTMLButtonElement>('.ratio-confirm-decline')!.disabled).toBe(false);
  });
});
