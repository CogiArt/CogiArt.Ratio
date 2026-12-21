// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { REQUEST_GUARD_HEADER, REQUEST_GUARD_HEADER_VALUE } from '../../domain/constants/api.constants';
import { ratioRequestInterceptor } from './ratio-request.interceptor';

describe('ratioRequestInterceptor', () => {
  let http: HttpClient;
  let backend: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([ratioRequestInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  it.each([['/api/mcp-client/connections'], ['api/session/login']])('adds the request guard header to the API call %s', (url) => {
    http.post(url, {}).subscribe();
    expect(backend.expectOne(url).request.headers.get(REQUEST_GUARD_HEADER)).toBe(REQUEST_GUARD_HEADER_VALUE);
  });

  it('leaves a call outside the API alone', () => {
    http.get('/assets/x.json').subscribe();
    expect(backend.expectOne('/assets/x.json').request.headers.has(REQUEST_GUARD_HEADER)).toBe(false);
  });
});
