// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Observable, of, throwError } from 'rxjs';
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

  function render(conversations: ConversationOverview[] = [], memory = memoryOverview(), keptDays: number | null = 30): void {
    TestBed.configureTestingModule({
      imports: [OverviewPageComponent],
      providers: [...ratioTestProviders(), provideRouter([]), { provide: AssistantModelService, useValue: { read: () => model() } }],
    });
    fixture = TestBed.createComponent(OverviewPageComponent);
    fixture.detectChanges();
    http().expectOne('/api/conversations').flush({ conversations, keptDays });
    http().expectOne('/api/memory').flush(memory);
    http().expectOne(PROMISES_URL).flush(promiseState());
    http().expectOne(`${PROMISES_URL}/offer`).flush({ offer: null });
    fixture.detectChanges();
  }

  beforeEach(() => {
    model = () => of({ configured: true, modelName: 'Example model' });
  });

  it('shows the five figures: waiting, to check, proposals, remembered and the model', () => {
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

    expect(numbers()).toEqual(['1', '2', '3', '1', 'ratio.overview.model.ready']);
    expect(element().textContent).toContain('Example model');
    expect(element().querySelector('.overview-start')).toBeNull();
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
    render([conversation()]);

    expect(hrefs('h2 a')).toEqual(['/ratio', '/ratio', '/memory', '/memory', '/settings?section=ai', '/ratio', '/memory']);
  });

  it('leads from a listed conversation to the conversation', () => {
    render([conversation({ id: 'now', current: true }), conversation({ id: 'past', current: false, startedUtc: '2026-12-01T08:00:00Z' })]);

    expect(hrefs('.tile-recent li a')).toEqual(['/ratio?conversation=current', '/ratio?conversation=past']);
    expect(element().querySelector('.tile-recent .row-title')?.textContent?.trim()).toBe('What came in today?');
  });

  it('lists the waiting proposals and leads to the memory', () => {
    render([], memoryOverview([], [memoryCandidate()]));

    expect(hrefs('.tile-suggestions li a')).toEqual(['/memory']);
    expect(element().querySelector('.tile-suggestions .row-title')?.textContent?.trim()).toBe('Keep answers short.');
  });

  it('adds the shown guesses of the weekly reading to the proposals and says where they are', () => {
    render();
    TestBed.inject(MemoryService).heardGuesses(2);
    fixture.detectChanges();

    expect(numbers()[2]).toBe('2');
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

    expect(numbers()[4]).toBe('ratio.overview.model.missing');
    expect(element().querySelector('.overview-start a')?.getAttribute('href')).toBe('/settings?section=ai');
  });

  it('names a first question as the next step when the model is ready', () => {
    render();

    expect(element().querySelector('.overview-start a')?.getAttribute('href')).toBe('/ratio?conversation=current');
  });

  it('says on the card that the model could not be read, not that it is missing', () => {
    model = () => throwError(() => new Error('down'));
    render();

    expect(numbers()).not.toContain('ratio.overview.model.missing');
    expect(element().querySelector('.tile-model .tile-error')).not.toBeNull();
    expect(element().querySelector('.overview-start')).toBeNull();
  });

  it('shows a failed load on its cards and reads again on retry', () => {
    TestBed.configureTestingModule({
      imports: [OverviewPageComponent],
      providers: [...ratioTestProviders(), provideRouter([]), { provide: AssistantModelService, useValue: { read: () => model() } }],
    });
    fixture = TestBed.createComponent(OverviewPageComponent);
    fixture.detectChanges();
    http().expectOne('/api/conversations').flush(null, { status: 500, statusText: 'Server Error' });
    http().expectOne('/api/memory').flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(element().querySelectorAll('.tile-error')).toHaveLength(6);
    expect(numbers()).toEqual(['ratio.overview.model.ready']);
    element().querySelector<HTMLButtonElement>('.tile-waiting .tile-error button')!.click();
    http().expectOne('/api/conversations');
    element().querySelector<HTMLButtonElement>('.tile-remembered .tile-error button')!.click();
    http().expectOne('/api/memory');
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
