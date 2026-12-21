// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Contract spec for the memory part of a shown run: a fake of the server keeps ONE state of waiting cards and active items and answers
 * every request from it, as the real routes do (a run read lists only cards that still wait and items that are still active; deciding
 * a card that no longer waits answers 409). The page's re-read after returning and after a 409 must then show the server's current truth.
 * The fake models the server contract; it does not prove the server (the Api tests do).
 */
import { HttpTestingController, TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { EMPTY_RUN_MEMORY } from '../../../domain/constants/memory.constants';
import { CANDIDATE_ID, ITEM_ID, memoryCandidate, memoryItem, memoryOverview } from '../../../testing/memory-fixtures.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { MainPageComponent } from './main-page.component';
import { RunView } from '../../../domain/models/runs/run-view.interface';

const RUN_ID = '11111111-1111-1111-1111-111111111111';
const NOT_ALLOWED = { code: 'NotAllowed' };
const CONFLICT = { status: 409, statusText: 'Conflict' };

function fakeServer(initial: { cards: string[]; items: string[] }) {
  const waitingCards = new Set(initial.cards);
  const activeItems = new Set(initial.items);
  let runReads = 0;

  function runView(): RunView {
    return {
      id: RUN_ID,
      status: 'Answered',
      stopReason: 'None',
      messages: [
        { role: 'Owner', text: 'Antworte immer kurz.', segments: [] },
        { role: 'Assistant', text: 'Understood', segments: [] },
      ],
      messageCount: 2,
      pending: [],
      notices: [],
      callNotices: [],
      memory: {
        ...EMPTY_RUN_MEMORY,
        state: 'Done',
        offered: waitingCards.has(CANDIDATE_ID) ? [memoryCandidate()] : [],
        stored: activeItems.has(ITEM_ID) ? [memoryItem()] : [],
      },
    };
  }

  function answer(request: TestRequest): void {
    const url = request.request.url;
    if (request.request.method === 'GET' && url === `/api/runs/${RUN_ID}`) {
      runReads++;
      request.flush(runView());
    } else if (request.request.method === 'POST' && url === `/api/memory/candidates/${CANDIDATE_ID}/decision`) {
      if (waitingCards.delete(CANDIDATE_ID)) {
        request.flush(memoryOverview([memoryItem()]));
      } else {
        request.flush(NOT_ALLOWED, CONFLICT);
      }
    } else if (request.request.method === 'GET' && url === '/api/speech/status') {
      request.error(new ProgressEvent('error'));
    } else {
      throw new Error(`Unexpected request ${request.request.method} ${url}`);
    }
  }

  return {
    runView,
    reads: () => runReads,
    decideOnTheMemoryPage: () => waitingCards.delete(CANDIDATE_ID),
    undoOnTheMemoryPage: () => activeItems.delete(ITEM_ID),
    serve: (controller: HttpTestingController) => controller.match(() => true).forEach(answer),
  };
}

describe('the memory part of a shown run follows the server', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [MainPageComponent], providers: ratioTestProviders() });
  });

  afterEach(() => {
    const http = TestBed.inject(HttpTestingController);
    http.match('/api/speech/status');
    http.verify();
  });

  function show(server: ReturnType<typeof fakeServer>) {
    const fixture = TestBed.createComponent(MainPageComponent);
    fixture.detectChanges();
    fixture.componentInstance.runs.set([server.runView()]);
    fixture.detectChanges();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  function leaveAndReturn(fixture: ReturnType<typeof show>['fixture']): void {
    fixture.componentRef.setInput('visible', false);
    fixture.detectChanges();
    fixture.componentRef.setInput('visible', true);
    fixture.detectChanges();
  }

  it('drops a card the owner decided on the memory page when the main page returns, with exactly one read', () => {
    const server = fakeServer({ cards: [CANDIDATE_ID], items: [] });
    const { fixture, element } = show(server);
    expect(element.querySelectorAll('ratio-memory-candidate-card').length).toBe(1);

    expect(server.decideOnTheMemoryPage()).toBe(true);
    leaveAndReturn(fixture);
    server.serve(TestBed.inject(HttpTestingController));
    fixture.detectChanges();

    expect(server.reads()).toBe(1);
    expect(element.querySelector('ratio-memory-candidate-card')).toBeNull();
  });

  it('keeps a card nobody decided when the main page returns', () => {
    const server = fakeServer({ cards: [CANDIDATE_ID], items: [] });
    const { fixture, element } = show(server);

    leaveAndReturn(fixture);
    server.serve(TestBed.inject(HttpTestingController));
    fixture.detectChanges();

    expect(server.reads()).toBe(1);
    expect(element.querySelectorAll('ratio-memory-candidate-card').length).toBe(1);
  });

  it('drops a stored item the owner undid on the memory page when the main page returns', () => {
    const server = fakeServer({ cards: [], items: [ITEM_ID] });
    const { fixture } = show(server);
    expect(fixture.componentInstance.runs()[0].memory.stored.length).toBe(1);

    expect(server.undoOnTheMemoryPage()).toBe(true);
    leaveAndReturn(fixture);
    server.serve(TestBed.inject(HttpTestingController));
    fixture.detectChanges();

    expect(server.reads()).toBe(1);
    expect(fixture.componentInstance.runs()[0].memory.stored).toEqual([]);
  });

  it('drops a stale card after the 409 of its decision, because the re-read no longer lists it', () => {
    const server = fakeServer({ cards: [CANDIDATE_ID], items: [] });
    const { fixture, element } = show(server);
    expect(server.decideOnTheMemoryPage()).toBe(true);

    (element.querySelector('.ratio-memory-accept') as HTMLButtonElement).click();
    const controller = TestBed.inject(HttpTestingController);
    server.serve(controller);
    server.serve(controller);
    fixture.detectChanges();

    expect(server.reads()).toBe(1);
    expect(element.querySelector('ratio-memory-candidate-card')).toBeNull();
  });
});
