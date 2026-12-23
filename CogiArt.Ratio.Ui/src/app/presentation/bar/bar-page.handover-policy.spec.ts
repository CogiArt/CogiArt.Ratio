// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { SessionStateName, SessionStateService } from '@cogiart/common/auth';
import { KC_HANDOVER_ID } from '@cogiart/common/bar';
import { KEEP_PROVEN_HAND_OVER_ORIGINS } from '../../domain/constants/bar-page.constants';
import { ConversationBroadcastChannel } from '../../infrastructure/broadcast/conversation-broadcast.channel';
import { fakeShellBridge, shellBridgeProvider } from '../../testing/fake-shell-bridge.testing';
import { FakeSessionState } from '../../testing/fake-session-state.testing';
import { ratioTestProviders } from '../../testing/ratio-test-providers.testing';
import { composerOf } from '../../testing/request-composer.testing';
import { fakeShellSignals, hostedShellHost, shellSignalsProvider } from '../../testing/shell-host.testing';
import { BarPageComponent } from './bar-page.component';
import { HAND_OVER_KEEPS_PROVEN_ORIGINS } from './hand-over-policy.token';

const ID = '11111111-1111-4111-8111-111111111111';
const RUNS_URL = '/api/runs';
const RUNS = [
  { origin: 'Typed', text: 'one' },
  { origin: 'Dictated', text: ' two' },
  { origin: 'Foreign', text: ' three' },
] as const;
const ONE_BLOCK = [{ kind: 'Pasted', text: 'one two three' }];
const KEPT = [
  { kind: 'Speech', text: 'one two' },
  { kind: 'Pasted', text: ' three' },
];

describe('BarPageComponent hand-over policy for proven origins', () => {
  let bridge: ReturnType<typeof fakeShellBridge>;
  let fixture: ComponentFixture<BarPageComponent>;
  let element: HTMLElement;
  let http: HttpTestingController;

  function mount(keeps?: boolean): void {
    bridge = fakeShellBridge();
    const incoming = new Subject<unknown>();
    TestBed.configureTestingModule({
      imports: [BarPageComponent],
      providers: [
        ...ratioTestProviders(),
        provideRouter([]),
        hostedShellHost(),
        shellSignalsProvider(fakeShellSignals()),
        shellBridgeProvider(bridge),
        { provide: SessionStateService, useValue: new FakeSessionState('SignedIn' as SessionStateName) },
        { provide: ConversationBroadcastChannel, useValue: { messages: incoming, post: vi.fn() } },
        { provide: KC_HANDOVER_ID, useValue: () => ID },
        ...(keeps === undefined ? [] : [{ provide: HAND_OVER_KEEPS_PROVEN_ORIGINS, useValue: keeps }]),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(BarPageComponent);
    element = fixture.nativeElement as HTMLElement;
    settle();
  }

  afterEach(() => {
    http.match('/api/speech/status');
    http.match('/api/runs/current');
    http.verify();
  });

  function settle(): void {
    fixture.detectChanges();
    TestBed.tick();
    fixture.detectChanges();
  }

  function offer(proof: Record<string, unknown>, mode: 'send' | 'move' = 'move'): void {
    bridge.post({ type: 'handover', id: ID, from: 'listen', mode, runs: RUNS, ...proof } as unknown as Parameters<typeof bridge.post>[0]);
    settle();
  }

  function commit(): void {
    bridge.post({ type: 'handover-commit', id: ID });
    settle();
  }

  const field = (): HTMLTextAreaElement => element.querySelector('#ratio-chat-input') as HTMLTextAreaElement;

  function enter(repeat = false): void {
    field().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true, repeat }));
    settle();
  }

  it('ships strict', () => {
    mount();

    expect(KEEP_PROVEN_HAND_OVER_ORIGINS).toBe(false);
    expect(TestBed.inject(HAND_OVER_KEEPS_PROVEN_ORIGINS)).toBe(false);
  });

  it('makes one pasted block of a proven text while the switch is off', () => {
    mount(false);
    offer({ provenOnThisPc: true });
    commit();

    expect(composerOf(fixture).segments()).toEqual(ONE_BLOCK);
  });

  it('keeps the origins of a proven text while the switch is on', () => {
    mount(true);
    offer({ provenOnThisPc: true });
    commit();

    expect(composerOf(fixture).segments()).toEqual(KEPT);
  });

  for (const [name, proof] of [['unproven', { provenOnThisPc: false }], ['without the flag', {}]] as const) {
    it(`makes one pasted block of a text ${name} while the switch is on`, () => {
      mount(true);
      offer(proof);
      commit();

      expect(composerOf(fixture).segments()).toEqual(ONE_BLOCK);
    });
  }

  it('keeps the origins of a commit that waited for a composition', async () => {
    mount(true);
    offer({ provenOnThisPc: true });
    field().dispatchEvent(new CompositionEvent('compositionstart', { data: '' }));
    settle();
    commit();
    expect(composerOf(fixture).segments()).toEqual([]);

    field().dispatchEvent(new CompositionEvent('compositionend', { data: '' }));
    await new Promise((resolve) => setTimeout(resolve, 5));
    settle();

    expect(composerOf(fixture).segments()).toEqual(KEPT);
  });

  it('never sends a received send by itself with the switch on, and a held Enter does not either', () => {
    mount(true);
    offer({ provenOnThisPc: true }, 'send');
    commit();
    enter(true);
    http.expectNone(RUNS_URL);

    field().dispatchEvent(new KeyboardEvent('keyup', { key: 'Enter', bubbles: true }));
    enter();
    field().dispatchEvent(new KeyboardEvent('keyup', { key: 'Enter', bubbles: true }));

    const request = http.expectOne(RUNS_URL);
    expect((request.request.body as { segments: unknown[] }).segments).toEqual(KEPT);
    request.flush(null, { status: 500, statusText: 'x' });
  });
});
