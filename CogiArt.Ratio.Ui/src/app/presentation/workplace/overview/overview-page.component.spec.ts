// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Observable, of, Subject, throwError } from 'rxjs';
import { MemoryService } from '../../../application/memory/memory.service';
import { AssistantModelService } from '../../../application/settings/assistant-model.service';
import { AssistantModel } from '../../../domain/models/settings/assistant-model.interface';
import { ConversationOverview } from '../../../domain/models/conversations/conversation-overview.interface';
import { conversation } from '../../../testing/conversation-fixtures.testing';
import { memoryCandidate, memoryItem, memoryOverview } from '../../../testing/memory-fixtures.testing';
import { PROMISES_URL, promiseState } from '../../../testing/promise-fixtures.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { hostedShellHost } from '../../../testing/shell-host.testing';
import { OverviewPageComponent } from './overview-page.component';

describe('OverviewPageComponent', () => {
  let fixture: ComponentFixture<OverviewPageComponent>;
  let model: () => Observable<AssistantModel>;

  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const http = (): HttpTestingController => TestBed.inject(HttpTestingController);
  const numbers = (): (string | undefined)[] => [...element().querySelectorAll('.hero-number')].map((node) => node.textContent?.trim());
  const hrefs = (selector: string): (string | null)[] => [...element().querySelectorAll(selector)].map((link) => link.getAttribute('href'));

  const parts = (): string[] =>
    [...element().querySelectorAll('.tile, ratio-promise-offer, ratio-open-items')].map((node) => {
      const host = node.closest('kc-overview-tile') ?? node;
      return host.className.match(/tile-[a-z]+/)?.[0] ?? host.tagName.toLowerCase();
    });
  const number = (tile: string): string | undefined => element().querySelector(`.${tile} .hero-number`)?.textContent?.trim();
  const retry = (tile: string): HTMLButtonElement => element().querySelector<HTMLButtonElement>(`.${tile} .tile-error button`)!;
  const failure = { status: 500, statusText: 'Server Error' };

  function start(): void {
    TestBed.configureTestingModule({
      imports: [OverviewPageComponent],
      providers: [...ratioTestProviders(), provideRouter([]), { provide: AssistantModelService, useValue: { read: () => model() } }],
    });
    fixture = TestBed.createComponent(OverviewPageComponent);
    fixture.detectChanges();
  }

  function render(conversations: ConversationOverview[] = [], memory = memoryOverview(), keptDays: number | null = 30): void {
    start();
    http().expectOne('/api/conversations').flush({ conversations, keptDays });
    http().expectOne('/api/memory').flush(memory);
    http().expectOne(PROMISES_URL).flush(promiseState());
    http().expectOne(`${PROMISES_URL}/offer`).flush({ offer: null });
    fixture.detectChanges();
  }

  beforeEach(() => {
    model = () => of({ configured: true, modelName: 'Example model' });
  });

  const busy = (): void =>
    render(
      [
        conversation({ id: 'a', status: 'AwaitingConfirmation', waitingApp: 'Dictor' }),
        conversation({ id: 'b', checkApps: ['Dictor'], current: false }),
        conversation({ id: 'c', checkApps: ['Dictor'], current: false }),
      ],
      memoryOverview(
        [memoryItem({ id: 'i' })],
        [memoryCandidate({ id: 'x' }), memoryCandidate({ id: 'y' }), memoryCandidate({ id: 'z' })],
      ),
    );

  it('puts what asks something above the offer, and what is only good to know below the conversations', () => {
    busy();

    expect(parts()).toEqual([
      'tile-waiting', 'tile-check', 'tile-suggested', 'ratio-promise-offer', 'ratio-open-items',
      'tile-recent', 'tile-suggestions', 'tile-remembered', 'tile-model',
    ]);
    expect([number('tile-waiting'), number('tile-check'), number('tile-suggested'), number('tile-remembered'), number('tile-model')])
      .toEqual(['1', '2', '3', '1', 'ratio.overview.model.ready']);
    expect(element().textContent).toContain('Example model');
    expect(element().querySelector('.overview-start')).toBeNull();
  });

  it('shows no card, and no empty row of cards, above the offer while every number is zero', () => {
    render([conversation()]);

    expect(parts()).toEqual(['ratio-promise-offer', 'ratio-open-items', 'tile-recent', 'tile-remembered', 'tile-model']);
    expect(element().querySelectorAll('kc-overview-grid')).toHaveLength(2);
  });

  it('shows no card above the offer while the conversations and the memory are under way', () => {
    start();

    expect(parts()).toEqual(['ratio-promise-offer', 'ratio-open-items', 'tile-recent', 'tile-remembered', 'tile-model']);
  });

  it('keeps the offer out of sight while a confirmation waits', () => {
    render([conversation({ id: 'a', status: 'AwaitingConfirmation', waitingApp: 'Dictor' })]);

    expect(element().querySelector('ratio-promise-offer')?.hasAttribute('hidden')).toBe(true);
  });

  it('asks for the offer inside the client shell as everywhere', () => {
    TestBed.configureTestingModule({
      imports: [OverviewPageComponent],
      providers: [
        ...ratioTestProviders(),
        provideRouter([]),
        hostedShellHost(),
        { provide: AssistantModelService, useValue: { read: () => model() } },
      ],
    });
    fixture = TestBed.createComponent(OverviewPageComponent);
    fixture.detectChanges();

    expect(element().querySelector('ratio-promise-offer')).not.toBeNull();
    expect(http().expectOne(`${PROMISES_URL}/offer`).request.method).toBe('POST');
  });

  it('leads from the card headings to their pages', () => {
    busy();

    expect(hrefs('h2 a')).toEqual(['/ratio', '/ratio', '/memory', '/ratio', '/memory', '/memory', '/settings?section=ai']);
  });

  it('leads from a listed conversation to the conversation', () => {
    render([conversation({ id: 'now', current: true }), conversation({ id: 'past', current: false, startedUtc: '2026-12-01T08:00:00Z' })]);

    expect(hrefs('.tile-recent li a')).toEqual(['/ratio?conversation=current', '/ratio?conversation=past']);
    expect(element().querySelector('.tile-recent .row-title')?.textContent?.trim()).toBe('What came in today?');
  });

  it('lists the waiting proposals and leads to the memory', () => {
    render([], memoryOverview([], [memoryCandidate()]));

    expect(hrefs('.tile-suggestions li a')).toEqual(['/memory']);
    expect(element().querySelector('.tile-suggestions .row-title')?.textContent?.trim()).toBe('Antworte immer kurz.');
  });

  it('names a proposed fact about the owner by its stored text, so two of one sentence differ', () => {
    render([], memoryOverview([], [
      memoryCandidate({ id: 'one', isFact: true, proposedText: 'Ist Gärtner' }),
      memoryCandidate({ id: 'two', isFact: true, proposedText: 'Kocht gern' }),
    ]));

    expect([...element().querySelectorAll('.tile-suggestions .row-title')].map((title) => title.textContent?.trim()).sort()).toEqual(['Ist Gärtner', 'Kocht gern']);
  });

  it('adds the shown guesses of the weekly reading to the proposals and says where they are', () => {
    render();
    TestBed.inject(MemoryService).heardGuesses(2);
    fixture.detectChanges();

    expect(number('tile-suggested')).toBe('2');
    expect(hrefs('.tile-suggestions h2 a')).toEqual(['/memory']);
    expect(element().querySelector('.tile-suggestions .list-empty')?.textContent).toContain('ratio.overview.suggestions.guesses');
    expect(element().querySelector('.overview-start')).toBeNull();
  });

  it('says how long conversations stay when none is there', () => {
    render();

    expect(element().querySelector('.tile-recent kc-overview-list')).toBeNull();
    expect(element().querySelector('.tile-recent')?.textContent).toContain('ratio.overview.recent.empty');
  });

  it('names no number while it is not known how long conversations stay', () => {
    render([], memoryOverview(), null);

    expect(element().querySelector('.tile-recent')?.textContent).toContain('ratio.overview.recent.empty-unknown');
  });

  it('names the AI access as the next step while no model is set up and nothing exists yet', () => {
    model = () => of({ configured: false, modelName: null });
    render();

    expect(number('tile-model')).toBe('ratio.overview.model.missing');
    expect(parts()[0]).toBe('tile-model');
    expect(element().querySelector('.overview-start a')?.getAttribute('href')).toBe('/settings?section=ai');
  });

  it('names a first question as the next step when the model is ready', () => {
    render();

    expect(element().querySelector('.overview-start a')?.getAttribute('href')).toBe('/ratio?conversation=current');
  });

  it('says above the offer that the model could not be read, not that it is missing', () => {
    model = () => throwError(() => new Error('down'));
    render();

    expect(numbers()).not.toContain('ratio.overview.model.missing');
    expect(parts()[0]).toBe('tile-model');
    expect(element().querySelector('.tile-model .tile-error')).not.toBeNull();
    expect(element().querySelector('.overview-start')).toBeNull();
  });

  it('tells a failed load once above the offer, keeps it below and reads again on retry', () => {
    start();
    http().expectOne('/api/conversations').flush(null, failure);
    http().expectOne('/api/memory').flush(null, failure);
    fixture.detectChanges();

    expect(parts()).toEqual([
      'tile-waiting', 'tile-suggested', 'ratio-promise-offer', 'ratio-open-items',
      'tile-recent', 'tile-suggestions', 'tile-remembered', 'tile-model',
    ]);
    expect(element().querySelectorAll('.tile-error')).toHaveLength(5);
    retry('tile-waiting').click();
    http().expectOne('/api/conversations');
    retry('tile-suggested').click();
    http().expectOne('/api/memory');
  });

  it('moves the focus to the page heading when a retry takes the focused card away', () => {
    start();
    http().expectOne('/api/conversations').flush(null, failure);
    TestBed.tick();
    retry('tile-waiting').focus();

    retry('tile-waiting').click();
    http().expectOne('/api/conversations').flush({ conversations: [], keptDays: 30 });
    TestBed.tick();

    expect(element().querySelector('.tile-waiting')).toBeNull();
    expect(document.activeElement).toBe(element().querySelector('h1'));
  });

  it('keeps the model card above while it is read again, then puts it below and the focus on the page heading', () => {
    const answer = new Subject<AssistantModel>();
    model = () => throwError(() => new Error('down'));
    render();
    retry('tile-model').focus();
    model = () => answer;

    retry('tile-model').click();
    TestBed.tick();

    expect(parts()[0]).toBe('tile-model');
    expect(document.activeElement).toBe(element().querySelector('h1'));

    answer.next({ configured: true, modelName: 'Example model' });
    TestBed.tick();

    expect(parts().at(-1)).toBe('tile-model');
    expect(document.activeElement).toBe(element().querySelector('h1'));
  });

  it('leaves the focus alone when the owner has left the card that moves', async () => {
    model = () => of({ configured: false, modelName: null });
    render();
    const link = element().querySelector<HTMLAnchorElement>('.tile-model h2 a')!;
    link.focus();
    link.blur();
    await Promise.resolve();
    model = () => of({ configured: true, modelName: 'Example model' });

    element().querySelector<HTMLButtonElement>('kc-overview-head button')!.click();
    TestBed.tick();

    expect(parts().at(-1)).toBe('tile-model');
    expect(document.activeElement).toBe(document.body);
  });

  it('moves the focus to the page heading when the focused card moves without a retry', () => {
    model = () => of({ configured: false, modelName: null });
    render();
    const read = new Subject<AssistantModel>();
    model = () => read;
    element().querySelector<HTMLButtonElement>('kc-overview-head button')!.click();
    element().querySelector<HTMLAnchorElement>('.tile-model h2 a')!.focus();

    read.next({ configured: true, modelName: 'Example model' });
    TestBed.tick();

    expect(parts().at(-1)).toBe('tile-model');
    expect(document.activeElement).toBe(element().querySelector('h1'));
  });

  it('lists what waits and what is to check among the open things, with links to the conversations', () => {
    render([
      conversation({ id: 'a', status: 'AwaitingConfirmation', waitingApp: 'Dictor', current: true }),
      conversation({ id: 'b', checkApps: ['Dictor'], current: false }),
      conversation({ id: 'c', current: false }),
    ]);

    expect(hrefs('.open-items-own li a')).toEqual(['/ratio?conversation=current', '/ratio?conversation=b']);
  });

  it('reads everything again with the command beside the title', () => {
    const read = vi.fn(() => of({ configured: true, modelName: 'Example model' }));
    model = read;
    render();

    element().querySelector<HTMLButtonElement>('kc-overview-head button')!.click();

    http().expectOne('/api/conversations');
    http().expectOne('/api/memory');
    expect(http().match('/api/open-items')).toHaveLength(2);
    http().expectOne(PROMISES_URL);
    expect(read).toHaveBeenCalledTimes(2);
  });
});
