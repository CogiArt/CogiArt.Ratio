// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { FakeSessionState } from '../../../testing/fake-session-state.testing';
import { mountRatioApp } from '../../../testing/ratio-app.testing';
import { hostedShellHost } from '../../../testing/shell-host.testing';

const EMPTY_OVERVIEW = { items: [], candidates: [], counts: { proposed: 0, kept: 0, rejected: 0, expired: 0 } };

describe('the way to the memory page', () => {
  it('leads from the settings to the memory and back when hosted', async () => {
    const app = await mountRatioApp(new FakeSessionState('SignedIn'), '/settings', [hostedShellHost()]);
    const follow = async (selector: string, url: string): Promise<void> => {
      (app.element.querySelector(selector) as HTMLAnchorElement).click();
      await vi.waitFor(() => expect(app.router.url).toBe(url));
      app.fixture.detectChanges();
    };

    await follow('#ratio-settings-memory-link', '/memory');
    TestBed.inject(HttpTestingController).expectOne('/api/memory').flush(EMPTY_OVERVIEW);
    await follow('#ratio-memory-settings-link', '/settings');
  });

  it('is not shown in a plain browser', async () => {
    const app = await mountRatioApp(new FakeSessionState('SignedIn'), '/settings');
    expect(app.element.querySelector('#ratio-settings-memory-link')).toBeNull();
    await app.go('/memory');
    TestBed.inject(HttpTestingController).expectOne('/api/memory').flush(EMPTY_OVERVIEW);
    expect(app.element.querySelector('#ratio-memory-settings-link')).toBeNull();
  });
});
