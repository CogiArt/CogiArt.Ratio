// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Adding an AI provider, or sending a stored one a new key or address, needs a fresh sign-in: the refusal of the API brings the
 * library's confirmation into the dialog on Ratio's settings page.
 */
import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { SettingsPageComponent } from './settings-page.component';

const PROVIDERS_URL = '/api/llm/providers';
const USAGE_TODAY = { counted: true, day: '2026-12-31', inputTokens: 0, outputTokens: 0, calls: 0, failedCalls: 0, estimatedCalls: 0 };
const PROVIDER = {
  providerId: 'example',
  providerName: 'Example',
  baseUrl: 'https://api.example.com/v1/',
  apiVersion: 'v1',
  priority: 100,
  requiresApiKey: true,
  hasApiKey: true,
  isEnabled: true,
  keyUnreadable: false,
  isShared: false,
};

describe('SettingsPageComponent AI provider changes that need a fresh sign-in', () => {
  let fixture: ComponentFixture<SettingsPageComponent>;
  let http: HttpTestingController;

  const inDialog = <T extends HTMLElement>(selector: string): T => document.querySelector<T>(selector)!;
  const settle = async (): Promise<void> => {
    fixture.detectChanges();
    await new Promise((resolve) => setTimeout(resolve));
    fixture.detectChanges();
  };
  const fill = (selector: string, value: string): void => {
    const input = inDialog<HTMLInputElement>(selector);
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };
  const click = async (selector: string): Promise<void> => {
    inDialog<HTMLButtonElement>(selector).click();
    await settle();
  };
  const refuse = async (method: string, url: string): Promise<void> => {
    http.expectOne({ method, url }).flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
    await settle();
    http.match('/api/session/second-factor').forEach((request) => request.flush({ totpEnabled: false }));
    await settle();
  };

  beforeEach(async () => {
    TestBed.configureTestingModule({ imports: [SettingsPageComponent], providers: [...ratioTestProviders(), provideRouter([])] });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SettingsPageComponent);
    document.body.appendChild(fixture.nativeElement);
    await settle();
    for (let round = 0; round < 3; round++) {
      for (const [url, body] of [[PROVIDERS_URL, [PROVIDER]], ['/api/llm/models', []], ['/api/llm/tasks', []], ['/api/llm/usage/today', USAGE_TODAY]] as const) {
        http
          .match((request) => request.method === 'GET' && request.url === url)
          .filter((request) => !request.cancelled)
          .forEach((request) => request.flush(structuredClone(body) as object));
      }
      await settle();
    }
  });

  afterEach(async () => {
    TestBed.inject(NgbModal).dismissAll();
    await settle();
    (fixture.nativeElement as HTMLElement).remove();
  });

  it('asks in the dialog that adds a provider', async () => {
    await click('.add-provider');
    fill('#kc-provider-add-id', 'other');
    fill('#kc-provider-add-name', 'Other');
    fill('#kc-provider-add-address', 'https://api.other.example.com/v1/');
    fill('#kc-provider-add-key', 'fake-key');
    await settle();

    await click('#kc-provider-add-submit');
    await refuse('POST', PROVIDERS_URL);

    expect(document.querySelector('#kc-provider-step-up kc-step-up-form')).not.toBeNull();
  });

  it.each([
    ['a new address', () => fill('#kc-provider-edit-address', 'https://api.elsewhere.example.com/v1/')],
    ['a new key', () => fill('#kc-provider-edit-key', 'fake-key')],
  ])('asks in the dialog that saves %s', async (_change, change) => {
    await click('.edit-button');
    change();
    await settle();

    await click('#kc-provider-edit-submit');
    await refuse('PUT', `${PROVIDERS_URL}/${PROVIDER.providerId}`);

    expect(document.querySelector('#kc-provider-step-up kc-step-up-form')).not.toBeNull();
  });
});
