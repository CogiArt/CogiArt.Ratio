// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { POLL_INTERVAL_MS, POLL_RETRIES } from '../../domain/constants/run.constants';
import { ratioTestProviders } from '../../testing/ratio-test-providers.testing';
import { answeredRun, RUN_A, waitingRun, workingRun } from '../../testing/run-fixtures.testing';
import { ConversationRunWatchService } from './conversation-run-watch.service';

const URL = `/api/runs/${RUN_A}?after=0`;

describe('ConversationRunWatchService', () => {
  let service: ConversationRunWatchService;
  let http: HttpTestingController;

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({ providers: [...ratioTestProviders(), ConversationRunWatchService] });
    service = TestBed.inject(ConversationRunWatchService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    vi.useRealTimers();
    http.verify();
  });

  const read = (): ReturnType<HttpTestingController['expectOne']> => {
    vi.advanceTimersByTime(POLL_INTERVAL_MS);
    return http.expectOne(URL);
  };

  it('counts a run as working from the start, follows it through a card and stops asking at its end', () => {
    service.follow(RUN_A);
    expect([service.working(), service.cardOpen()]).toEqual([true, false]);

    read().flush(waitingRun(RUN_A, 1));
    expect([service.working(), service.cardOpen()]).toEqual([false, true]);
    read().flush(workingRun(RUN_A, 1));
    expect([service.working(), service.cardOpen()]).toEqual([true, false]);
    read().flush(answeredRun(RUN_A, 1));
    expect([service.working(), service.cardOpen()]).toEqual([false, false]);
    vi.advanceTimersByTime(POLL_INTERVAL_MS * 3);
    http.expectNone(URL);
  });

  it('lets go of a run the server no longer knows', () => {
    service.follow(RUN_A);
    read().flush(null, { status: 404, statusText: 'Not Found' });

    expect(service.working()).toBe(false);
  });

  it('lets go after the retries of a read that keeps failing', () => {
    service.follow(RUN_A);
    for (let attempt = 0; attempt <= POLL_RETRIES; attempt++) {
      vi.advanceTimersByTime(attempt === 0 ? POLL_INTERVAL_MS : POLL_INTERVAL_MS * 2);
      http.expectOne(URL).flush(null, { status: 500, statusText: 'Error' });
    }

    expect(service.working()).toBe(false);
  });

  it('asks nothing after stop', () => {
    service.follow(RUN_A);
    service.stop();
    vi.advanceTimersByTime(POLL_INTERVAL_MS * 3);

    expect(service.working()).toBe(false);
    http.expectNone(URL);
  });
});
