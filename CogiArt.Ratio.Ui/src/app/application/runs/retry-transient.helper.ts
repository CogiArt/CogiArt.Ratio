// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Repeats a read that failed for a moment (server away, network, 5xx) as the run poll does: POLL_RETRIES times, POLL_INTERVAL_MS
 * apart. A refusal (4xx: unknown run, no session) is passed on at once.
 */
import { HttpErrorResponse } from '@angular/common/http';
import { MonoTypeOperatorFunction, retry, throwError, timer } from 'rxjs';
import { HTTP_BAD_REQUEST, HTTP_SERVER_ERROR, POLL_INTERVAL_MS, POLL_RETRIES } from '../../domain/constants/run.constants';

const isRefusal = (error: unknown): boolean =>
  error instanceof HttpErrorResponse && error.status >= HTTP_BAD_REQUEST && error.status < HTTP_SERVER_ERROR;

export function retryTransient<T>(): MonoTypeOperatorFunction<T> {
  return retry({ count: POLL_RETRIES, delay: (error: unknown) => (isRefusal(error) ? throwError(() => error) : timer(POLL_INTERVAL_MS)) });
}
