// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { KcShellHostService } from '@cogiart/common/core';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { fakeShellBridge, shellBridgeProvider } from '../../testing/fake-shell-bridge.testing';
import { FakeSessionState } from '../../testing/fake-session-state.testing';
import { mountRatioApp, RatioApp } from '../../testing/ratio-app.testing';
import { provideSectionOutline } from './provide-section-outline';

const TOTP_STATUS = { totpEnabled: false, totpEnrolledUtc: null, recoveryCodesLeft: 0, canDisable: true, replaceNeedsCurrentCode: false };
const TOTP_ON = { ...TOTP_STATUS, totpEnabled: true, totpEnrolledUtc: '2026-12-01T10:00:00Z', recoveryCodesLeft: 8 };
const ENROLMENT = { secret: 'ABCDEFGH', otpAuthUri: 'otpauth://totp/x?secret=ABCDEFGH', expiresUtc: '2027-01-01T00:00:00Z', enrolmentId: null };
const NOTES = { providers: [], onlyAtSource: [], skippedModels: [], switchedOffModels: [], addressChanges: [] };
const SOURCE = { state: 'None', sourceName: null, sourceAddress: null, lastCheckUtc: null, lastSuccessUtc: null, problem: 'None', notes: NOTES };
const MCP_SETTINGS = {
  allowedHttpsHosts: [],
  callDeadlineSeconds: 30,
  maxResponseBytes: 1,
  maxToolCallsPerRun: 1,
  maxConcurrentCalls: 1,
  maxConnections: 5,
};
const SETTLE_TURNS = 5;
const CONNECTION = {
  id: 'c1',
  key: 'dictor',
  name: 'Dictor',
  baseUrl: 'http://127.0.0.1:5200',
  displaySuffix: 'abcd',
  tokenSetUtc: '2026-12-01T10:00:00Z',
  enabled: true,
  serverName: null,
  serverVersion: null,
  acceptedServerName: null,
  acceptedServerVersion: null,
  serverChanged: false,
  protocolVersion: null,
  scopesSeen: null,
  lastCheckedUtc: null,
  lastStatus: 'Ok',
  toolCounts: { accepted: 0, new: 0, changed: 0, gone: 0, unusable: 0 },
};

interface Jump {
  readonly app: RatioApp;
  readonly http: HttpTestingController;
  readonly element: HTMLElement;
  readonly settle: () => Promise<void>;
  readonly flush: (url: string, body: unknown) => Promise<void>;
  readonly click: (selector: string) => Promise<void>;
  readonly ask: (page: 'settings' | 'profile') => Promise<string>;
}

async function mounted(url: string, totp: unknown = TOTP_STATUS): Promise<Jump> {
  const bridge = fakeShellBridge();
  const app = await mountRatioApp(new FakeSessionState('SignedIn'), url, [
    { provide: KcShellHostService, useValue: { isHosted: signal(true), contract: signal(1) } },
    shellBridgeProvider(bridge),
    provideSectionOutline(),
  ]);
  const http = TestBed.inject(HttpTestingController);
  const element = app.element;
  const settle = async (): Promise<void> => {
    for (let turn = 0; turn < SETTLE_TURNS; turn++) {
      app.fixture.detectChanges();
      await new Promise((resolve) => setTimeout(resolve));
    }
    app.fixture.detectChanges();
  };
  const flush = async (address: string, body: unknown): Promise<void> => {
    const requests = http.match(address);
    expect(requests.length, address).toBeGreaterThan(0);
    requests.forEach((request) => request.flush(body as object));
    await settle();
  };
  const click = async (selector: string): Promise<void> => {
    (element.querySelector(selector) as HTMLButtonElement).click();
    await settle();
  };
  const ask = async (page: 'settings' | 'profile'): Promise<string> => {
    bridge.post({ type: 'open', page, section: 'conduct', top: 0 });
    await settle();
    return app.router.url;
  };
  if (url === '/settings') {
    await flush('/api/session/second-factor', totp);
    await flush('/api/app-link/source', SOURCE);
    await flush('/api/mcp-client/settings', MCP_SETTINGS);
    await flush('/api/mcp-client/connections', [CONNECTION]);
  }
  return { app, http, element, settle, flush, click, ask };
}

const type = (element: HTMLElement, selector: string, value: string): void => {
  (element.querySelector(selector) as HTMLInputElement).value = value;
};

const menu = async (jump: Jump, item: string): Promise<void> => {
  await jump.click('.actions-menu-trigger');
  await jump.click(`.${item}`);
};

describe('a section jump from the client shell', () => {
  afterEach(() => TestBed.inject(NgbModal).dismissAll());

  it('leaves the settings when nothing there would be lost', async () => {
    const jump = await mounted('/settings');

    expect(await jump.ask('profile')).toBe('/profile');
  });

  it('keeps a typed code of another app', async () => {
    const jump = await mounted('/settings');
    type(jump.element, '#kc-app-link-code-input', 'ABC-123');

    expect(await jump.ask('profile')).toBe('/settings');
  });

  it('keeps the page while the code of another app is being redeemed', async () => {
    const jump = await mounted('/settings');
    type(jump.element, '#kc-app-link-code-input', 'ABC-123');
    await jump.click('#kc-app-link-connect');

    expect(await jump.ask('profile')).toBe('/settings');
  });

  it('keeps an unconfirmed authenticator secret, also before a code is typed', async () => {
    const jump = await mounted('/settings');
    await jump.click('#kc-totp-start');
    await jump.flush('/api/session/totp/enrolment', ENROLMENT);
    expect(jump.element.querySelector('#kc-totp-secret')).not.toBeNull();

    expect(await jump.ask('profile')).toBe('/settings');
  });

  it('keeps the recovery codes that are shown once', async () => {
    const jump = await mounted('/settings', TOTP_ON);
    await jump.click('#kc-totp-renew');
    await jump.flush('/api/session/recovery-codes', { recoveryCodes: ['one', 'two'] });
    jump.http.match('/api/session/second-factor').forEach((request) => request.flush(TOTP_ON));
    await jump.settle();
    expect(jump.element.querySelector('kc-recovery-codes')).not.toBeNull();

    expect(await jump.ask('profile')).toBe('/settings');
  });

  it('keeps the page while new recovery codes are on their way', async () => {
    const jump = await mounted('/settings', TOTP_ON);
    await jump.click('#kc-totp-renew');

    expect(await jump.ask('profile')).toBe('/settings');
  });

  it('keeps the form that asks for the password again', async () => {
    const jump = await mounted('/settings', TOTP_ON);
    await jump.click('#kc-totp-renew');
    jump.http
      .expectOne('/api/session/recovery-codes')
      .flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
    await jump.settle();
    expect(jump.element.querySelector('kc-step-up-form')).not.toBeNull();

    expect(await jump.ask('profile')).toBe('/settings');
  });

  it('keeps the open panel for a new connection', async () => {
    const jump = await mounted('/settings');
    await jump.click('#kc-mcp-client-add');

    expect(await jump.ask('profile')).toBe('/settings');
  });

  it.each(['connection-replace-secret', 'connection-change-address'])('keeps the open credentials form (%s)', async (item) => {
    const jump = await mounted('/settings');
    await menu(jump, item);

    expect(await jump.ask('profile')).toBe('/settings');
  });

  it('keeps the open rename field, also when it was emptied', async () => {
    const jump = await mounted('/settings');
    await menu(jump, 'connection-rename');
    type(jump.element, '.rename-input', '');

    expect(await jump.ask('profile')).toBe('/settings');
  });

  it('keeps a tool policy that was picked and not saved', async () => {
    const jump = await mounted('/settings');
    await jump.click('.connection-tools');
    await jump.flush('/api/mcp-client/connections/c1/tools', [
      {
        id: 't1',
        name: 'search',
        title: null,
        description: 'Searches',
        inputSchema: {},
        hints: { readOnly: true, destructive: false, idempotent: true, openWorld: false },
        state: 'New',
        policy: 'Off',
        effectivePolicy: 'Off',
        suggestedPolicy: 'Off',
        mayBeAllowed: true,
        seenFingerprint: 'f',
        accepted: null,
        unusableReason: null,
        firstSeenUtc: '2026-12-01T10:00:00Z',
        lastSeenUtc: '2026-12-01T10:00:00Z',
        acceptedUtc: null,
        goneUtc: null,
      },
    ]);
    const radios = jump.element.querySelectorAll<HTMLInputElement>('.tool-policy input[type=radio]');
    radios[1].click();
    await jump.settle();

    expect(await jump.ask('profile')).toBe('/settings');
  });

  it('keeps an open dialog', async () => {
    const jump = await mounted('/settings');
    TestBed.inject(NgbModal).open('open');
    await jump.settle();

    expect(await jump.ask('profile')).toBe('/settings');
  });

  it('keeps the memory page while a candidate or item is edited', async () => {
    const jump = await mounted('/memory');
    const editor = document.createElement('textarea');
    (jump.element.querySelector('ratio-memory-page') as HTMLElement).appendChild(editor);

    expect(await jump.ask('settings')).toBe('/memory');
  });

  it('goes ahead from the main page, which stays mounted and has no composer inside the client shell', async () => {
    const jump = await mounted('/ratio');
    expect(jump.element.querySelector('ratio-request-composer')).toBeNull();

    expect(await jump.ask('settings')).toBe('/settings');
    expect(jump.element.querySelector('ratio-main-page')).not.toBeNull();
  });
});
