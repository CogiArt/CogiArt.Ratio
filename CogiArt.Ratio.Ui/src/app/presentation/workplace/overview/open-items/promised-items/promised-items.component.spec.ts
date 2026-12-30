// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { HelpRequestService } from '../../../../../application/promises/help-request.service';
import { PromiseLine } from '../../../../../domain/models/promises/promise-line.interface';
import { promiseLine, PROMISES_URL, promiseState } from '../../../../../testing/promise-fixtures.testing';
import { ratioTestProviders } from '../../../../../testing/ratio-test-providers.testing';
import { PromisedItemsComponent } from './promised-items.component';

const DECISION_URL = `${PROMISES_URL}/promise/decision`;

describe('PromisedItemsComponent', () => {
  let fixture: ComponentFixture<PromisedItemsComponent>;
  let counts: (number | null)[];
  let vanished: number;

  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const http = (): HttpTestingController => TestBed.inject(HttpTestingController);
  const click = (selector: string): void => element().querySelector<HTMLButtonElement>(selector)!.click();

  afterEach(() => {
    http().verify();
    element().remove();
  });

  function create(): void {
    TestBed.configureTestingModule({ imports: [PromisedItemsComponent], providers: [...ratioTestProviders(), provideRouter([{ path: '**', children: [] }])] });
    fixture = TestBed.createComponent(PromisedItemsComponent);
    counts = [];
    vanished = 0;
    fixture.componentInstance.openCount.subscribe((count) => counts.push(count));
    fixture.componentInstance.vanished.subscribe(() => vanished++);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
  }

  function render(...lines: PromiseLine[]): void {
    create();
    http().expectOne(PROMISES_URL).flush(promiseState({ lines }));
    fixture.detectChanges();
  }

  it('shows nothing while there is no line', () => {
    render();

    expect(element().textContent?.trim()).toBe('');
    expect(counts).toEqual([0]);
  });

  it('hands an open line over for help with its quiet button, and no ended one has the button', () => {
    render(promiseLine(), promiseLine({ id: 'ended', end: 'Done' }));

    expect(element().querySelectorAll('.promised-help')).toHaveLength(1);
    click('.promised-help');

    expect(TestBed.inject(HelpRequestService).preview()).toEqual({ promiseId: 'promise', text: 'ratio.help.prepared-quote' });
  });

  it('shows the matter and the words as plain text, with the way to the conversation', () => {
    render(promiseLine({ matter: '<b>Pay</b>' }));

    expect(element().querySelector('.promised-name')?.textContent).toBe('<b>Pay</b>');
    expect(element().querySelector('.promised-quote')?.textContent).toBe('I will send the file');
    expect(element().querySelector('.promised-link')?.getAttribute('href')).toBe('/ratio?conversation=66666666-6666-6666-6666-666666666666');
  });

  it('offers no way to a conversation and no second keeping on a kept line, and says that it stays', () => {
    render(promiseLine({ kept: true, quote: null, runId: null, conversationId: null }));

    expect(element().querySelector('.promised-link, .promised-quote, .promised-keep')).toBeNull();
    expect(element().querySelector('.promised-kept')?.textContent).toContain('ratio.promises.keep-hint');
  });

  it.each([
    ['.promised-done', 'Done'],
    ['.promised-not-needed', 'NotNeeded'],
    ['.promised-no-promise', 'NoPromise'],
    ['.promised-keep', 'Keep'],
  ])('sends the click on %s and waits for the answer', (selector, decision) => {
    render(promiseLine());

    click(selector);
    fixture.detectChanges();
    expect(element().querySelector<HTMLButtonElement>(selector)!.disabled).toBe(true);
    const request = http().expectOne(DECISION_URL);
    expect(request.request.body).toEqual({ decision });
    request.flush(promiseState({ lines: [] }));
    fixture.detectChanges();

    expect(element().querySelector('.promised-row')).toBeNull();
    expect(vanished).toBe(1);
  });

  it('ignores the second click of a double click and takes a key press', () => {
    render(promiseLine());
    const done = element().querySelector<HTMLButtonElement>('.promised-done')!;

    done.dispatchEvent(new MouseEvent('click', { detail: 2 }));
    http().expectNone(DECISION_URL);
    done.dispatchEvent(new MouseEvent('click', { detail: 0 }));

    http().expectOne(DECISION_URL);
  });

  it('keeps the group while reading again and moves the focus to its heading after a refused click', () => {
    render(promiseLine());
    const done = element().querySelector<HTMLButtonElement>('.promised-done')!;
    done.focus();
    done.click();
    http().expectOne(DECISION_URL).flush(null, { status: 404, statusText: 'Not Found' });
    expect(document.activeElement?.id).toBe('ratio-promised-title');
    http().expectOne(PROMISES_URL).flush(promiseState());
    fixture.detectChanges();

    fixture.componentInstance.reload();
    fixture.detectChanges();
    expect(element().querySelector('.promised-error')).not.toBeNull();
    http().expectOne(PROMISES_URL).flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(element().querySelector('.promised-error')).not.toBeNull();
    expect(counts.at(-1)).toBeNull();
  });

  it('takes an ended line back, says until when that goes, and counts only open ones', () => {
    render(promiseLine({ end: 'Done' }));

    expect(counts).toEqual([0]);
    expect(element().querySelector('.promised-done, .promised-keep, .promised-no-promise')).toBeNull();
    expect(element().textContent).toContain('ratio.promises.undo-hint');
    click('.promised-undo');
    const request = http().expectOne(DECISION_URL);
    expect(request.request.body).toEqual({ decision: 'Undo' });
    request.flush(promiseState({ lines: [promiseLine()] }));
    fixture.detectChanges();

    expect(counts).toEqual([0, 1]);
    expect(element().querySelector('.promised-done')).not.toBeNull();
    expect(document.activeElement?.id).toBe('ratio-promised-title');
  });

  it('keeps the error of a refused click and reads the lines anew', () => {
    render(promiseLine());

    click('.promised-done');
    http().expectOne(DECISION_URL).flush(null, { status: 404, statusText: 'Not Found' });
    http().expectOne(PROMISES_URL).flush(promiseState({ lines: [] }));
    fixture.detectChanges();

    expect(element().querySelector('.promised-error')).not.toBeNull();
    expect(element().querySelector('.promised-row')).toBeNull();
  });

  it('says when the lines could not be loaded and tries again', () => {
    create();
    http().expectOne(PROMISES_URL).flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    expect(counts).toEqual([null]);

    click('#ratio-promised-retry');
    http().expectOne(PROMISES_URL).flush(promiseState({ lines: [promiseLine()] }));
    fixture.detectChanges();

    expect(element().querySelector('.promised-error')).toBeNull();
    expect(element().querySelectorAll('.promised-row')).toHaveLength(1);
  });
});
