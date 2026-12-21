// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { PreferenceSyncService } from '@cogiart/common/appearance';
import { SessionStateService } from '@cogiart/common/auth';
import { AppComponent } from './app.component';
import { EMPTY_RUN_MEMORY } from './domain/constants/memory.constants';
import { RatioNotifier } from './presentation/toast/ratio-notifier';
import { MainPageComponent } from './presentation/workplace/main/main-page.component';
import { RunView } from './domain/models/runs/run-view.interface';
import { beforeInput, inputEvent } from './testing/input-events.testing';
import { memoryCandidate } from './testing/memory-fixtures.testing';
import { ratioTestProviders } from './testing/ratio-test-providers.testing';

interface FakeState {
  state: string;
}

describe('AppComponent', () => {
  let state: ReturnType<typeof signal<FakeState | null>>;
  let loadPreferences: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    state = signal<FakeState | null>(null);
    loadPreferences = vi.fn();
    TestBed.configureTestingModule({
      imports: [AppComponent],
      providers: [
        ...ratioTestProviders(),
        {
          provide: SessionStateService,
          useValue: { state, errorKey: signal(null), load: () => of(null), signOut: () => of(null) },
        },
        { provide: PreferenceSyncService, useValue: { load: loadPreferences } },
      ],
    });
  });

  const render = (value: FakeState | null): HTMLElement => {
    state.set(value);
    const fixture = TestBed.createComponent(AppComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  it('shows the setup card when no owner exists', () => {
    const element = render({ state: 'SetupRequired' });
    expect(element.querySelector('kc-setup-card')).not.toBeNull();
    expect(element.querySelector('ratio-main-page')).toBeNull();
  });

  it('shows the sign-in card when signed out', () => {
    const element = render({ state: 'SignedOut' });
    expect(element.querySelector('kc-sign-in-card')).not.toBeNull();
    expect(element.querySelector('ratio-main-page')).toBeNull();
  });

  it('shows the main page when signed in and switches to the settings', () => {
    const fixture = TestBed.createComponent(AppComponent);
    state.set({ state: 'SignedIn' });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('ratio-main-page')).not.toBeNull();

    (element.querySelector('#ratio-nav-settings') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(element.querySelector('ratio-settings-page')).not.toBeNull();
    expect(element.querySelector<HTMLElement>('ratio-main-page')?.hidden).toBe(true);
  });

  it('opens the settings when a notice on the main page asks for them', () => {
    const fixture = TestBed.createComponent(AppComponent);
    state.set({ state: 'SignedIn' });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    const main = fixture.debugElement.query((node) => node.name === 'ratio-main-page');
    main.triggerEventHandler('openSettings', 'ai');
    fixture.detectChanges();

    expect(element.querySelector('ratio-settings-page')).not.toBeNull();
    expect(element.querySelector('#ratio-nav-settings')?.getAttribute('aria-current')).toBe('page');
  });

  it('switches to the memory page, which loads the memory', () => {
    const fixture = TestBed.createComponent(AppComponent);
    state.set({ state: 'SignedIn' });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    (element.querySelector('#ratio-nav-memory') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(element.querySelector('ratio-memory-page')).not.toBeNull();
    expect(element.querySelector('#ratio-nav-memory')?.getAttribute('aria-current')).toBe('page');
    TestBed.inject(HttpTestingController).expectOne('/api/memory').flush({ items: [], candidates: [], counts: { proposed: 0, kept: 0, rejected: 0, expired: 0 } });
  });

  it('loads the server preferences once the owner is signed in', () => {
    const fixture = TestBed.createComponent(AppComponent);
    fixture.detectChanges();
    expect(loadPreferences).not.toHaveBeenCalled();

    state.set({ state: 'SignedIn' });
    TestBed.tick();
    expect(loadPreferences).toHaveBeenCalledTimes(1);
  });

  describe('main page kept alive', () => {
    const RUN_ID = '33333333-3333-3333-3333-333333333333';
    const emptyMemory = EMPTY_RUN_MEMORY;

    function run(status: string, pending: RunView['pending'], messageCount: number): RunView {
      return {
        id: RUN_ID,
        status: status as RunView['status'],
        stopReason: 'None',
        messages: [{ role: 'Owner', text: 'Hello', segments: [] }],
        messageCount,
        pending,
        notices: [],
        callNotices: [],
        memory: emptyMemory,
      };
    }

    function signedIn() {
      const fixture = TestBed.createComponent(AppComponent);
      state.set({ state: 'SignedIn' });
      fixture.detectChanges();
      const element = fixture.nativeElement as HTMLElement;
      const main = () => fixture.debugElement.query((node) => node.name === 'ratio-main-page');
      const go = (id: string) => {
        (element.querySelector(id) as HTMLButtonElement).click();
        fixture.detectChanges();
      };
      return { fixture, element, main, go };
    }

    it('keeps the same main page with its draft, run and confirmation card while the memory page is open', () => {
      const { fixture, element, main, go } = signedIn();
      const http = TestBed.inject(HttpTestingController);
      const before = main().componentInstance as MainPageComponent;
      before.draft.set('unsent words');
      before.runs.set([
        run('AwaitingConfirmation', [{ id: 'p1', connectionName: 'Dictor', toolName: 'create_draft', title: null, arguments: '{}', expiresUtc: '2026-12-18T12:00:00Z', earlierCallMayHaveRun: false }], 1),
      ]);
      fixture.detectChanges();
      expect(element.querySelector('.ratio-confirm-app')).not.toBeNull();

      go('#ratio-nav-memory');
      http.expectOne('/api/memory').flush({ items: [], candidates: [], counts: { proposed: 0, kept: 0, rejected: 0, expired: 0 } });
      expect(element.querySelector('ratio-memory-page')).not.toBeNull();
      expect(main().nativeElement.hidden).toBe(true);

      go('#ratio-nav-main');
      const after = main().componentInstance as MainPageComponent;
      expect(after).toBe(before);
      expect(main().nativeElement.hidden).toBe(false);
      expect(element.querySelector('ratio-memory-page')).toBeNull();
      expect(after.draft()).toBe('unsent words');
      expect(after.runs()[0].id).toBe(RUN_ID);
      expect(element.querySelector('.ratio-confirm-app')).not.toBeNull();
    });

    it('reads the memory part of a run with a card once when the owner returns from the memory page', () => {
      const { fixture, main, go } = signedIn();
      const http = TestBed.inject(HttpTestingController);
      const page = main().componentInstance as MainPageComponent;
      const offered = { ...run('Answered', [], 1), memory: { ...emptyMemory, state: 'Done' as const, offered: [memoryCandidate()] } };
      page.runs.set([offered]);
      fixture.detectChanges();

      go('#ratio-nav-memory');
      http.expectOne('/api/memory').flush({ items: [], candidates: [], counts: { proposed: 0, kept: 0, rejected: 0, expired: 0 } });
      http.expectNone((request) => request.url === `/api/runs/${RUN_ID}`);

      go('#ratio-nav-main');
      http.expectOne((request) => request.url === `/api/runs/${RUN_ID}`).flush({ ...offered, memory: emptyMemory });
      expect(page.runs()[0].memory.offered).toEqual([]);
    });

    it('keeps polling a working run while the main page is hidden and starts no second poll chain on return', () => {
      vi.useFakeTimers();
      try {
        const { fixture, main, go } = signedIn();
        const http = TestBed.inject(HttpTestingController);
        const field = main().nativeElement.querySelector('#ratio-chat-input') as HTMLTextAreaElement;
        field.dispatchEvent(beforeInput('insertText', 'Hello'));
        field.value = 'Hello';
        field.dispatchEvent(inputEvent('insertText', 'Hello'));
        fixture.detectChanges();
        (main().nativeElement.querySelector('.kc-bar-send') as HTMLButtonElement).click();
        http.expectOne('/api/runs').flush(run('Working', [], 1));
        fixture.detectChanges();

        go('#ratio-nav-memory');
        http.expectOne('/api/memory').flush({ items: [], candidates: [], counts: { proposed: 0, kept: 0, rejected: 0, expired: 0 } });

        const poll = () => http.match((request) => request.url === `/api/runs/${RUN_ID}`);
        vi.advanceTimersByTime(1000);
        let requests = poll();
        expect(requests.length).toBe(1);
        requests[0].flush(run('Working', [], 1));

        go('#ratio-nav-main');
        vi.advanceTimersByTime(1000);
        requests = poll();
        expect(requests.length).toBe(1);
        requests[0].flush(run('Working', [], 1));
        vi.advanceTimersByTime(1000);
        requests = poll();
        expect(requests.length).toBe(1);
        requests[0].flush(run('Answered', [], 1));
        vi.advanceTimersByTime(3000);
        expect(poll().length).toBe(0);
      } finally {
        vi.useRealTimers();
      }
    });
  });

  describe('toasts', () => {
    it.each(['SignedIn', 'SignedOut', 'SetupRequired'])('mounts the toast host exactly once while the session is %s', (value) => {
      const element = render({ state: value });
      expect(element.querySelectorAll('ratio-toast-host').length).toBe(1);
    });

    it('shows a library confirmation as a polite status toast and an error as an alert, and has no status line any more', () => {
      const fixture = TestBed.createComponent(AppComponent);
      state.set({ state: 'SignedIn' });
      fixture.detectChanges();
      const notifier = TestBed.inject(RatioNotifier);

      notifier.success('common.saved');
      notifier.error('ratio.memory.error.failed');
      fixture.detectChanges();

      const element = fixture.nativeElement as HTMLElement;
      const toasts = Array.from(element.querySelectorAll<HTMLElement>('.ratio-toast'));
      expect(toasts.map((toast) => toast.getAttribute('role'))).toEqual(['status', 'alert']);
      expect(element.querySelector('#ratio-status')).toBeNull();
    });
  });
});
