// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { APPROVE, CARD_HOLD_MS, DECLINE } from '../../../domain/constants/run.constants';
import { PendingConfirmation } from '../../../domain/models/runs/pending-confirmation.interface';
import { fakeSpeechOutput, speechOutputProvider } from '../../../testing/fake-speech-output.testing';
import { fakeArgumentsLayout } from '../../../testing/arguments-layout.testing';
import { CARD_A, CARD_B, RUN_A, waitingRun } from '../../../testing/run-fixtures.testing';
import { ConfirmArgumentsComponent } from '../confirm-arguments/confirm-arguments.component';
import { ConversationLogComponent } from './conversation-log.component';

const HEIGHT = 100;
const CUT = 400;

describe('Allow rests while the arguments of a generic card are not all shown', () => {
  let layout: { height: number; content: number };
  let restore: () => void;
  let resized: (width: number, height: number) => void;

  beforeEach(() => {
    vi.useFakeTimers();
    layout = { height: HEIGHT, content: CUT };
    restore = fakeArgumentsLayout(() => layout);
    vi.stubGlobal(
      'ResizeObserver',
      class {
        constructor(callback: ResizeObserverCallback) {
          resized = (width, height) => callback([{ contentRect: { width, height } } as ResizeObserverEntry], this as unknown as ResizeObserver);
        }
        observe(): void {}
        disconnect(): void {}
      },
    );
  });

  afterEach(() => {
    restore();
    vi.unstubAllGlobals();
    vi.useRealTimers();
  });

  function render(cards: Partial<PendingConfirmation>[] = [{}]) {
    TestBed.configureTestingModule({
      imports: [ConversationLogComponent, TranslateModule.forRoot()],
      providers: [provideHttpClient(), provideHttpClientTesting(), speechOutputProvider(fakeSpeechOutput()), RunConversationService],
    });
    const fixture = TestBed.createComponent(ConversationLogComponent);
    const element = fixture.nativeElement as HTMLElement;
    const conversation = TestBed.inject(RunConversationService);
    const decide = vi.spyOn(conversation, 'decide').mockImplementation(() => undefined);
    const run = waitingRun(RUN_A, 1, CARD_A);
    const ids = [CARD_A, CARD_B];
    conversation.append({ ...run, pending: cards.map((card, index) => ({ ...run.pending[0], id: ids[index], ...card })) });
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
    const find = <T extends HTMLElement = HTMLElement>(selector: string, card = CARD_A) =>
      element.querySelector<T>(`#ratio-confirm-${card} ${selector}`);
    const approve = (card = CARD_A) => find<HTMLButtonElement>('.ratio-confirm-approve', card)!;
    const click = (selector: string, card = CARD_A) => {
      find<HTMLButtonElement>(selector, card)!.click();
      settle();
    };
    const resting = (card = CARD_A) => approve(card).getAttribute('aria-disabled') === 'true';
    const reason = (card = CARD_A) => find('.ratio-confirm-resting', card);
    const narrow = (width: number) => {
      resized(width, 600);
      settle();
    };
    return { element, find, approve, click, resting, reason, decide, narrow, settle, show };
  }

  it('says why, keeps the button focusable and passes nothing on by a click', () => {
    const { approve, resting, reason, decide } = render();

    expect(resting()).toBe(true);
    expect(approve().disabled).toBe(false);
    expect(reason()!.textContent?.trim()).toBe('ratio.confirm.allow-resting');
    expect(approve().getAttribute('aria-describedby')).toBe(reason()!.id);
    approve().focus();
    expect(document.activeElement).toBe(approve());

    approve().click();

    expect(decide).not.toHaveBeenCalled();
  });

  it('keeps a resting Allow reachable by the pointer: marked by aria-disabled, without the class that swallows clicks', () => {
    const { approve } = render();

    expect(approve().getAttribute('aria-disabled')).toBe('true');
    expect(approve().classList.contains('disabled')).toBe(false);
  });

  it('holds Allow when the sentence disappears after "Show all" stood open, the first hold being over', () => {
    const { approve, find, reason, show } = render();

    find<HTMLButtonElement>('.ratio-confirm-arguments-more')!.click();
    show();
    vi.advanceTimersByTime(CARD_HOLD_MS);
    show();

    expect(reason()).toBeNull();
    expect(approve().disabled).toBe(true);
    vi.advanceTimersByTime(CARD_HOLD_MS);
    show();
    expect(approve().disabled).toBe(false);
  });

  it('holds Allow when the sentence disappears by the first measurement, taken at a click', () => {
    layout = { height: 0, content: 0 };
    const { approve, reason, show, decide } = render();
    layout = { height: HEIGHT, content: HEIGHT };

    approve().click();
    show();

    expect(decide).not.toHaveBeenCalled();
    expect(reason()).toBeNull();
    expect(approve().disabled).toBe(true);
    vi.advanceTimersByTime(CARD_HOLD_MS);
    show();
    expect(approve().disabled).toBe(false);
  });

  it('always lets the owner decline', () => {
    const { find, click, decide } = render();

    expect(find<HTMLButtonElement>('.ratio-confirm-decline')!.getAttribute('aria-disabled')).toBeNull();
    click('.ratio-confirm-decline');

    expect(decide).toHaveBeenCalledWith(expect.anything(), expect.anything(), DECLINE);
  });

  it('lets Allow work after one "Show all", also when collapsed again', () => {
    const { approve, click, resting, reason, decide } = render();

    click('.ratio-confirm-arguments-more');
    expect(resting()).toBe(false);
    expect(reason()).toBeNull();
    expect(approve().getAttribute('aria-describedby')).toBeNull();
    click('.ratio-confirm-arguments-more');
    expect(resting()).toBe(false);
    click('.ratio-confirm-approve');

    expect(decide).toHaveBeenCalledWith(expect.anything(), expect.anything(), APPROVE);
  });

  it('counts "Show all" for its own card only', () => {
    const { click, resting } = render([{}, {}]);

    click('.ratio-confirm-arguments-more', CARD_A);

    expect(resting(CARD_A)).toBe(false);
    expect(resting(CARD_B)).toBe(true);
  });

  it('rests and says so while the box was not measured yet', () => {
    layout = { height: 0, content: 0 };
    const { approve, resting, reason, decide } = render();

    expect(resting()).toBe(true);
    expect(reason()!.textContent?.trim()).toBe('ratio.confirm.allow-measuring');
    expect(approve().getAttribute('aria-describedby')).toBe(reason()!.id);
    approve().click();
    expect(decide).not.toHaveBeenCalled();
  });

  it('measures at a click on a card that no observer measured, and lets the next click through', () => {
    layout = { height: 0, content: 0 };
    const { click, resting, decide } = render();
    layout = { height: HEIGHT, content: HEIGHT };

    click('.ratio-confirm-approve');
    expect(decide).not.toHaveBeenCalled();
    expect(resting()).toBe(false);
    click('.ratio-confirm-approve');

    expect(decide).toHaveBeenCalledTimes(1);
  });

  it('measures when the window becomes visible again', () => {
    layout = { height: 0, content: 0 };
    const { resting, settle } = render();
    layout = { height: HEIGHT, content: HEIGHT };

    document.dispatchEvent(new Event('visibilitychange'));
    settle();

    expect(resting()).toBe(false);
  });

  it('keeps resting when "Show all" is collapsed before it stood for the hold time', () => {
    const { find, click, resting, show, settle } = render();
    const more = () => find<HTMLButtonElement>('.ratio-confirm-arguments-more')!;

    more().click();
    show();
    vi.advanceTimersByTime(CARD_HOLD_MS - 1);
    expect(resting()).toBe(true);
    click('.ratio-confirm-arguments-more');
    settle();

    expect(resting()).toBe(true);
  });

  it('takes a held key away from "Show all", so it cannot flap open and shut', () => {
    const { find } = render();
    const press = (repeat: boolean) => {
      const event = new KeyboardEvent('keydown', { key: 'Enter', repeat, bubbles: true, cancelable: true });
      find('.ratio-confirm-arguments-more')!.dispatchEvent(event);
      return event.defaultPrevented;
    };

    expect(press(false)).toBe(false);
    expect(press(true)).toBe(true);
  });

  it('starts over when the arguments of a box change', () => {
    const fixture = TestBed.configureTestingModule({ imports: [ConfirmArgumentsComponent, TranslateModule.forRoot()] }).createComponent(
      ConfirmArgumentsComponent,
    );
    const box = fixture.componentInstance;
    const show = () => {
      TestBed.tick();
      fixture.detectChanges();
      TestBed.tick();
      fixture.detectChanges();
    };
    fixture.componentRef.setInput('text', '{"first": true}');
    show();
    box.toggle();
    show();
    vi.advanceTimersByTime(CARD_HOLD_MS);
    expect(box.readable()).toBe(true);

    fixture.componentRef.setInput('text', '{"second": true}');
    show();

    expect(box.shownAll()).toBe(false);
    expect(box.expanded()).toBe(false);
    expect(box.readable()).toBe(false);
  });

  it('does not rest when everything fits, and rests once a narrower window cuts', () => {
    layout = { height: HEIGHT, content: HEIGHT };
    const { resting, find, narrow } = render();
    narrow(800);
    expect(resting()).toBe(false);
    expect(find('.ratio-confirm-resting')).toBeNull();

    layout = { height: HEIGHT, content: CUT };
    narrow(300);

    expect(resting()).toBe(true);
  });

  it('measures again at the click, so a cut that no observer reported yet still rests', () => {
    layout = { height: HEIGHT, content: HEIGHT };
    const { approve, resting, decide } = render();
    expect(resting()).toBe(false);

    layout = { height: HEIGHT, content: CUT };
    approve().click();

    expect(decide).not.toHaveBeenCalled();
  });

  it('stays active after "Show all" when a narrower window cuts again', () => {
    const { click, resting, narrow } = render();
    click('.ratio-confirm-arguments-more');
    click('.ratio-confirm-arguments-more');

    narrow(300);

    expect(resting()).toBe(false);
  });

  it('leaves a plain card as it was, also with cut arguments under Details', () => {
    const plain = { template: 'DictorDraft' as const, text: 'Dear team', form: 'letter', orderId: null };
    const { resting, find, click, decide } = render([{ plain }]);

    expect(resting()).toBe(false);
    expect(find('.ratio-confirm-resting')).toBeNull();
    click('.ratio-confirm-approve');

    expect(decide).toHaveBeenCalledWith(expect.anything(), expect.anything(), APPROVE);
  });
});
