// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { SettingsPageComponent } from './settings-page.component';

const STATUS_URL = '/api/app-link/source';
const PREVIEW_URL = '/api/app-link/source/preview';
const APPLY_URL = '/api/app-link/source/apply';
const REFRESH_URL = '/api/app-link/source/refresh';
const USAGE_TODAY = { counted: true, day: '2026-12-31', inputTokens: 0, outputTokens: 0, calls: 0, failedCalls: 0, estimatedCalls: 0 };
const SOURCE = { sourceName: 'Example Source', sourceAddress: 'https://source.example.com/' };
const CHECKED = '2026-12-22T16:19:24.353277Z';

const entry = (providerId: string, providerName: string, kind: string) => ({ providerId, providerName, kind, baseUrl: null });
const notes = (...providers: object[]) => ({ providers, skippedModels: [], switchedOffModels: [], onlyAtSource: [], addressChanges: [] });
const status = (state: string, shown: object | null = null) => ({
  state,
  ...(state === 'None' ? { sourceName: null, sourceAddress: null } : SOURCE),
  lastCheckUtc: state === 'None' ? null : CHECKED,
  lastSuccessUtc: state === 'Active' ? CHECKED : null,
  problem: 'None',
  notes: shown,
});
const provider = (changes: object = {}) => ({
  providerId: 'deepseek',
  providerName: 'DeepSeek',
  baseUrl: 'https://api.deepseek.com/v1/',
  apiVersion: 'v1',
  priority: 0,
  requiresApiKey: true,
  hasApiKey: false,
  isEnabled: false,
  keyUnreadable: false,
  isShared: false,
  ...changes,
});
const PRESETS = [provider(), provider({ providerId: 'ollama', providerName: 'Ollama', baseUrl: 'http://localhost:11434/v1/', requiresApiKey: false })];
const SHARED = [provider({ hasApiKey: true, isEnabled: true, isShared: true })];

describe('SettingsPageComponent AI providers from another app', () => {
  let fixture: ComponentFixture<SettingsPageComponent>;
  let http: HttpTestingController;

  const find = <T extends HTMLElement>(selector: string): T | null => (fixture.nativeElement as HTMLElement).querySelector<T>(selector);
  const tile = (): HTMLElement => find('#ratio-settings-app-link')!;

  const settle = async (): Promise<void> => {
    fixture.detectChanges();
    await new Promise((resolve) => setTimeout(resolve));
    fixture.detectChanges();
  };
  const answer = async (method: string, url: string, body: object): Promise<void> => {
    http.expectOne({ method, url }).flush(body);
    await settle();
  };
  const answerLists = async (providers: object[]): Promise<void> => {
    for (let round = 0; round < 3; round++) {
      for (const [url, body] of [['/api/llm/providers', providers], ['/api/llm/models', []], ['/api/llm/tasks', []], ['/api/llm/usage/today', USAGE_TODAY]] as const) {
        http
          .match((request) => request.method === 'GET' && request.url === url)
          .filter((request) => !request.cancelled)
          .forEach((request) => request.flush(body as object[]));
      }
      await settle();
    }
  };
  const open = async (linkStatus: { state: string }, providers: object[] = PRESETS): Promise<void> => {
    fixture = TestBed.createComponent(SettingsPageComponent);
    await settle();
    await answer('GET', STATUS_URL, linkStatus);
    if (linkStatus.state === 'Active' || linkStatus.state === 'Preview') await answer('POST', REFRESH_URL, linkStatus);
    await answerLists(providers);
  };
  const type = async (code: string): Promise<void> => {
    find<HTMLInputElement>('#kc-app-link-code-input')!.value = code;
    find('#kc-app-link-connect')!.click();
    await settle();
  };
  const refuseForFreshSignIn = async (url: string): Promise<void> => {
    http.expectOne({ method: 'POST', url }).flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
    await settle();
    http.match('/api/session/second-factor').forEach((request) => request.flush({ totpEnabled: false }));
    await settle();
  };

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [SettingsPageComponent], providers: [...ratioTestProviders(), provideRouter([])] });
    http = TestBed.inject(HttpTestingController);
  });

  it('places the card of CogiArt.Common inside the AI section', async () => {
    await open(status('None'), []);

    expect(find('kc-llm-settings-section #ratio-settings-app-link kc-app-link-source-card')).not.toBeNull();
  });

  it('puts the card first and recommends it while no provider is entered', async () => {
    await open(status('None'));

    expect(tile().classList).toContain('is-first');
    expect(find('#ratio-settings-app-link-recommended')?.textContent).toContain('ratio.settings.app-link-recommended');
  });

  it.each([
    ['a stored key', [provider({ hasApiKey: true })]],
    ['an enabled local provider', [provider({ requiresApiKey: false, isEnabled: true })]],
    ['a shared provider', SHARED],
  ])('leaves the card in its place with %s', async (_case, providers) => {
    await open(status('None'), providers);

    expect(tile().classList).not.toContain('is-first');
    expect(find('#ratio-settings-app-link-recommended')).toBeNull();
  });

  it('does not recommend the card when the providers are locked', async () => {
    fixture = TestBed.createComponent(SettingsPageComponent);
    await settle();
    await answer('GET', '/api/llm/administration', { providerSettingsLocked: true, allowKeyOverPlainHttp: false });
    await answer('GET', STATUS_URL, status('None'));
    await answerLists(PRESETS);

    expect(tile().classList).not.toContain('is-first');
  });

  it('asks for a fresh sign-in inside the card when connecting and when applying', async () => {
    await open(status('None'));
    await type('kc-link-code');
    await refuseForFreshSignIn(STATUS_URL);
    expect(find('#ratio-settings-app-link kc-step-up-form')).not.toBeNull();

    await type('kc-link-code');
    await answer('POST', STATUS_URL, status('Preview'));
    await answer('GET', PREVIEW_URL, { contentTag: 'tag-1', ...SOURCE, notes: notes(entry('deepseek', 'DeepSeek', 'Shared')) });
    find('#kc-app-link-apply')!.click();
    await settle();
    await refuseForFreshSignIn(APPLY_URL);

    expect(find('#ratio-settings-app-link kc-step-up-form')).not.toBeNull();
  });

  it('connects, previews and applies; the shared provider is then managed in the source', async () => {
    await open(status('None'));
    await type('kc-link-code');
    await answer('POST', STATUS_URL, status('Preview'));
    await answer('GET', PREVIEW_URL, { contentTag: 'tag-1', ...SOURCE, notes: notes(entry('deepseek', 'DeepSeek', 'Shared')) });

    find('#kc-app-link-apply')!.click();
    await settle();
    const apply = http.expectOne({ method: 'POST', url: APPLY_URL });
    expect(apply.request.body).toEqual({ contentTag: 'tag-1' });
    apply.flush(status('Active', notes(entry('deepseek', 'DeepSeek', 'Shared'))));
    await settle();
    await answerLists(SHARED);

    expect(tile().classList).not.toContain('is-first');
    expect(find('.managed-note')?.textContent).toContain('ai-settings.provider.managed-in');
  });
});
