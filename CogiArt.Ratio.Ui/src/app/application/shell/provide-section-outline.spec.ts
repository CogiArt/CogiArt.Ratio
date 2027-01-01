// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { KcShellHostService } from '@cogiart/common/core';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { fakeShellBridge, shellBridgeProvider } from '../../testing/fake-shell-bridge.testing';
import { FakeSessionState } from '../../testing/fake-session-state.testing';
import { memoryCandidate, memoryOverview } from '../../testing/memory-fixtures.testing';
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
const SPEECH_SETTINGS = {
  engine: 'LocalStt',
  spokenReplies: false,
  replyVoice: 'none',
  aiCorrection: false,
  cleanup: false,
  cleanupService: 'NotConfigured',
  cleanupOftenSlow: false,
  recognitionModel: 'parakeet',
  usableCloudModels: [],
};
const SPEECH_STATUS = { engine: 'LocalStt', ready: true, reason: null, chosenModel: 'Installed' };
const EMPTY_PAGE = { items: [], total: 0, totalCount: 0, page: 1, pageSize: 20 };
const OTHER_SETTINGS_ANSWERS: readonly (readonly [string, unknown])[] = [
  ['/api/llm/providers', []],
  ['/api/llm/models', []],
  ['/api/llm/tasks', []],
  ['/api/llm/models/sync-log?limit=20', []],
  ['/api/llm/administration', { providerSettingsLocked: false }],
  ['/api/mcp-client/audit?page=1&pageSize=20', EMPTY_PAGE],
  ['/api/speech/settings', SPEECH_SETTINGS],
  ['/api/speech/status', SPEECH_STATUS],
];
const SETTLE_TURNS = 5;
const FULL_PAGE_TIMEOUT_MS = 20_000;
const CONNECTION = {
  id: 'c1',
  key: 'dictor',
  name: 'Dictor',
  baseUrl: 'http://127.0.0.1:5200',
  displaySuffix: 'abcd',
  tokenSetUtc: '2026-12-01T10:00:00Z',
  tokenExpiresUtc: null,
  tokenRenewedUtc: null,
  tokenRenewalFailedUtc: null,
  madeBySetup: false,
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
  readonly session: FakeSessionState;
  readonly http: HttpTestingController;
  readonly element: HTMLElement;
  readonly settle: () => Promise<void>;
  readonly flush: (url: string, body: unknown) => Promise<void>;
  readonly click: (selector: string) => Promise<void>;
  readonly ask: (page: 'settings' | 'profile') => Promise<string>;
}

async function mounted(url: string, totp: unknown = TOTP_STATUS): Promise<Jump> {
  const bridge = fakeShellBridge();
  const session = new FakeSessionState('SignedIn');
  const app = await mountRatioApp(session, url, [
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
    await app.fixture.whenStable();
    await settle();
    return app.router.url;
  };
  if (url === '/profile') {
    await flush('/api/session/second-factor', totp);
    await settle();
  }
  if (url === '/settings') {
    await flush('/api/app-link/source', SOURCE);
    await flush('/api/mcp-client/settings', MCP_SETTINGS);
    await flush('/api/mcp-client/connections', [CONNECTION]);
    for (const [address, body] of OTHER_SETTINGS_ANSWERS) {
      http.match(address).forEach((request) => request.flush(body as object));
    }
    await settle();
  }
  return { app, session, http, element, settle, flush, click, ask };
}

const type = (element: HTMLElement, selector: string, value: string): void => {
  const field = element.querySelector(selector) as HTMLInputElement;
  field.value = value;
  field.dispatchEvent(new Event('input', { bubbles: true }));
};

const menu = async (jump: Jump, item: string): Promise<void> => {
  await jump.click('.actions-menu-trigger');
  await jump.click(`.${item}`);
};

describe('a section jump from the client shell', { timeout: FULL_PAGE_TIMEOUT_MS }, () => {
  afterEach(() => TestBed.inject(NgbModal).dismissAll());

  it.each([
    ['off', TOTP_STATUS],
    ['on', TOTP_ON],
  ])('leaves the loaded profile when nothing there would be lost (authenticator %s)', async (_state, totp) => {
    const jump = await mounted('/profile', totp);

    expect(await jump.ask('settings')).toBe('/settings');
  });

  it('leaves the loaded settings when nothing there would be lost', async () => {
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
    const jump = await mounted('/profile');
    await jump.click('#kc-totp-start');
    await jump.flush('/api/session/totp/enrolment', ENROLMENT);
    expect(jump.element.querySelector('#kc-totp-secret')).not.toBeNull();

    expect(await jump.ask('settings')).toBe('/profile');
  });

  it('keeps the recovery codes that are shown once', async () => {
    const jump = await mounted('/profile', TOTP_ON);
    await jump.click('#kc-totp-renew');
    await jump.flush('/api/session/recovery-codes', { recoveryCodes: ['one', 'two'] });
    jump.http.match('/api/session/second-factor').forEach((request) => request.flush(TOTP_ON));
    await jump.settle();
    expect(jump.element.querySelector('kc-recovery-codes')).not.toBeNull();

    expect(await jump.ask('settings')).toBe('/profile');
  });

  it('keeps the page while new recovery codes are on their way', async () => {
    const jump = await mounted('/profile', TOTP_ON);
    await jump.click('#kc-totp-renew');

    expect(await jump.ask('settings')).toBe('/profile');
  });

  it('keeps the form that asks for the password again', async () => {
    const jump = await mounted('/profile', TOTP_ON);
    await jump.click('#kc-totp-renew');
    jump.http
      .expectOne('/api/session/recovery-codes')
      .flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
    await jump.settle();
    expect(jump.element.querySelector('kc-step-up-form')).not.toBeNull();

    expect(await jump.ask('settings')).toBe('/profile');
  });

  it('keeps a filled panel for a new connection', async () => {
    const jump = await mounted('/settings');
    await jump.click('#kc-mcp-client-add');
    type(jump.element, '#kc-mcp-client-add-token', 'secret');

    expect(await jump.ask('profile')).toBe('/settings');
  });

  it.each(['connection-replace-secret', 'connection-change-address'])('keeps a filled credentials form (%s)', async (item) => {
    const jump = await mounted('/settings');
    await menu(jump, item);
    type(jump.element, '.credentials-secret', 'secret');

    expect(await jump.ask('profile')).toBe('/settings');
  });

  it('keeps the open rename field, also when it was emptied', async () => {
    const jump = await mounted('/settings');
    await menu(jump, 'connection-rename');
    type(jump.element, '.rename-input', '');

    expect(await jump.ask('profile')).toBe('/settings');
  });

  it.each([false, true])('keeps a tool policy that was picked and not yet stored (save on the way: %s)', async (saving) => {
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
    if (saving) await jump.click('.tool-save');

    expect(await jump.ask('profile')).toBe('/settings');
  });

  it('keeps the dialog for a new AI provider', async () => {
    const jump = await mounted('/settings');
    await jump.click('.add-provider');
    expect(document.querySelector('#kc-provider-add-id')).not.toBeNull();

    expect(await jump.ask('profile')).toBe('/settings');
  });

  it('keeps any other open dialog', async () => {
    const jump = await mounted('/settings');
    TestBed.inject(NgbModal).open('open');
    await jump.settle();

    expect(await jump.ask('profile')).toBe('/settings');
  });

  it('keeps the memory page while a candidate is edited', async () => {
    const jump = await mounted('/memory');
    await jump.flush('/api/memory', memoryOverview([], [memoryCandidate()]));
    await jump.click('.ratio-memory-change');
    expect(jump.element.querySelector('textarea.ratio-memory-edit')).not.toBeNull();

    expect(await jump.ask('settings')).toBe('/memory');
  });

  it('goes ahead from the main page, which stays mounted and has no composer inside the client shell', async () => {
    const jump = await mounted('/ratio');
    expect(jump.element.querySelector('ratio-request-composer')).toBeNull();

    expect(await jump.ask('settings')).toBe('/settings');
    expect(jump.element.querySelector('ratio-main-page')).not.toBeNull();
  });
});

describe('leaving a page inside the app', { timeout: FULL_PAGE_TIMEOUT_MS }, () => {
  afterEach(() => TestBed.inject(NgbModal).dismissAll());

  const dialog = (): Element | null => document.querySelector('ngb-modal-window');
  const leave = async (jump: Jump, url = '/ratio'): Promise<string> => {
    void jump.app.router.navigateByUrl(url);
    await jump.settle();
    return jump.app.router.url;
  };

  it('asks before an unconfirmed authenticator secret is left', async () => {
    const jump = await mounted('/profile');
    await jump.click('#kc-totp-start');
    await jump.flush('/api/session/totp/enrolment', ENROLMENT);

    expect(await leave(jump)).toBe('/profile');
    expect(dialog()?.textContent).toContain('frame.discard-once-message');
  });

  it('asks before recovery codes shown once are left', async () => {
    const jump = await mounted('/profile', TOTP_ON);
    await jump.click('#kc-totp-renew');
    await jump.flush('/api/session/recovery-codes', { recoveryCodes: ['one', 'two'] });
    jump.http.match('/api/session/second-factor').forEach((request) => request.flush(TOTP_ON));
    await jump.settle();

    expect(await leave(jump)).toBe('/profile');
    expect(dialog()?.textContent).toContain('frame.discard-once-message');
  });

  it('asks before the form that wants the password again is left', async () => {
    const jump = await mounted('/profile', TOTP_ON);
    await jump.click('#kc-totp-renew');
    jump.http
      .expectOne('/api/session/recovery-codes')
      .flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
    await jump.settle();

    expect(await leave(jump)).toBe('/profile');
    expect(dialog()?.textContent).toContain('frame.discard-message');
  });

  it('asks before an edited memory candidate is left', async () => {
    const jump = await mounted('/memory');
    await jump.flush('/api/memory', memoryOverview([], [memoryCandidate()]));
    await jump.click('.ratio-memory-change');

    expect(await leave(jump)).toBe('/memory');
    expect(dialog()?.textContent).toContain('frame.discard-message');
  });

  it.each(['/settings', '/profile', '/memory'])('leaves the untouched page %s without a question', async (url) => {
    const jump = await mounted(url, TOTP_ON);
    if (url === '/memory') await jump.flush('/api/memory', memoryOverview([], [memoryCandidate()]));

    expect(await leave(jump)).toBe('/ratio');
    expect(dialog()).toBeNull();
  });

  it('still asks for what the owner typed while the session state is unknown', async () => {
    const jump = await mounted('/memory');
    await jump.flush('/api/memory', memoryOverview([], [memoryCandidate()]));
    await jump.click('.ratio-memory-change');
    jump.session.state.set(null);

    expect(await leave(jump)).toBe('/memory');
    expect(dialog()).not.toBeNull();
  });

  it('no longer holds an unconfirmed secret once the session is unknown after a sign-out', async () => {
    const jump = await mounted('/profile');
    await jump.click('#kc-totp-start');
    await jump.flush('/api/session/totp/enrolment', ENROLMENT);
    expect(jump.element.textContent).toContain(ENROLMENT.secret);
    jump.session.state.set(null);
    await jump.settle();

    expect(jump.element.textContent).not.toContain(ENROLMENT.secret);
    expect(await leave(jump)).toBe('/ratio');
    expect(dialog()).toBeNull();
  });

  it('leaves for the sign-in page without a question when the session ended', async () => {
    const jump = await mounted('/profile');
    await jump.click('#kc-totp-start');
    await jump.flush('/api/session/totp/enrolment', ENROLMENT);
    jump.session.set('SignedOut');
    await jump.settle();
    await jump.app.fixture.whenStable();

    expect(jump.app.router.url).toContain('/login');
    expect(dialog()).toBeNull();
  });
});
