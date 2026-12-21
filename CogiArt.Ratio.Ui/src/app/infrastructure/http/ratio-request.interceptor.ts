// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Adds the request guard header of the Ratio API (X-Ratio-Request: 1) to every request below /api. The API refuses every
 * state-changing request without it (CSRF defence on top of the SameSite cookie and the library's Origin rule).
 */
import { HttpInterceptorFn } from '@angular/common/http';
import { API_PATH_PREFIX, REQUEST_GUARD_HEADER, REQUEST_GUARD_HEADER_VALUE } from '../../domain/constants/api.constants';

export const ratioRequestInterceptor: HttpInterceptorFn = (request, next) =>
  request.url.startsWith(API_PATH_PREFIX) || request.url.startsWith(API_PATH_PREFIX.slice(1))
    ? next(request.clone({ setHeaders: { [REQUEST_GUARD_HEADER]: REQUEST_GUARD_HEADER_VALUE } }))
    : next(request);
