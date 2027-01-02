// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { join } from 'path';
import { HttpTestingController } from '@angular/common/http/testing';
import { signal, WritableSignal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { SessionStateService } from '@cogiart/common/auth';
import { KC_SPEECH_SETTINGS_OPENER, KcShellHostService } from '@cogiart/common/core';
import { KcAppFrameComponent } from '@cogiart/common/frame';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { TranslateService } from '@ngx-translate/core';
import { ConversationsStore } from '../../../application/conversations/conversations.store';
import { EMPTY_RUN_MEMORY } from '../../../domain/constants/memory.constants';
import { READINESS_RECHECK_MS } from '../../../domain/constants/run.constants';
import { RunView } from '../../../domain/models/runs/run-view.interface';
import { provideSectionOutline } from '../../../application/shell/provide-section-outline';
import { fakeShellBridge, shellBridgeProvider } from '../../../testing/fake-shell-bridge.testing';
import { conversationChannelProvider, fakeConversationChannel } from '../../../testing/conversation-channel.testing';
import { FakeSessionState, sessionState } from '../../../testing/fake-session-state.testing';
import { beforeInput, inputEvent } from '../../../testing/input-events.testing';
import { memoryCandidate } from '../../../testing/memory-fixtures.testing';
import { mountRatioApp, RatioApp } from '../../../testing/ratio-app.testing';
import { composerOf } from '../../../testing/request-composer.testing';
import { ToastService } from '../../toast/toast.service';
import { ShellComponent } from './shell.component';
import { MainPageComponent } from '../../workplace/main/main-page.component';

const RUN_ID = '33333333-3333-3333-3333-333333333333';
const EMPTY_OVERVIEW = { items: [], candidates: [], counts: { proposed: 0, kept: 0, rejected: 0, expired: 0 } };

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
    memory: EMPTY_RUN_MEMORY,
  };
}

const signedIn = (url = '/ratio'): Promise<RatioApp> => mountRatioApp(new FakeSessionState('SignedIn'), url);
const mainPage = (app: RatioApp) => app.fixture.debugElement.query((node) => node.name === 'ratio-main-page');
const hostedProviders = [{ provide: KcShellHostService, useValue: { isHosted: signal(true), contract: signal(1) } }];
const hostedApp = (url = '/ratio'): Promise<RatioApp> => mountRatioApp(new FakeSessionState('SignedIn'), url, hostedProviders);
const outside = { report: () => undefined, onAction: () => () => undefined, othersUnsaved: () => false };
const framedApp = (url = '/ratio'): Promise<RatioApp> => mountRatioApp(new FakeSessionState('SignedIn'), url, [{ provide: KC_FRAME_OUTSIDE, useValue: outside }]);
const contentHidden = (app: RatioApp): boolean => (mainPage(app).nativeElement.querySelector('.ratio-main') as HTMLElement).hasAttribute('hidden');
const flushMemory = (): void => TestBed.inject(HttpTestingController).expectOne('/api/memory').flush(EMPTY_OVERVIEW);

describe('ShellComponent', () => {
  describe('frame', () => {
    it('shows the role logo named after the app, the sign-out, the nav landmark and the footer link', async () => {
      const { element } = await signedIn();
      expect(element.querySelector('.kc-frame-logo')?.getAttribute('aria-label')).toBe('frame.logo-start-page');
      expect(element.querySelector('.kc-frame-logo kc-icon-brain')).not.toBeNull();
      expect(element.querySelector('header .kc-frame-sign-out')).not.toBeNull();
      expect(element.querySelector('nav')?.getAttribute('aria-label')).toBe('frame.navigation');
      expect(element.querySelectorAll('main:not([hidden] main)').length).toBe(1);
      const source = element.querySelector('footer a') as HTMLAnchorElement;
      expect(source.getAttribute('rel')).toBe('noopener noreferrer');
      expect(source.getAttribute('target')).toBe('_blank');
    });

    it('shows the search over the conversations and their filter on the main page and the memory', async () => {
      const app = await signedIn();
      expect(app.element.querySelector('.kc-frame-search input')?.getAttribute('placeholder')).toBe('ratio.conversations.search');
      expect(app.element.querySelectorAll('.kc-frame-filter option').length).toBe(4);
      await app.go('/memory');
      flushMemory();
      expect(app.element.querySelector('.kc-frame-search')?.hasAttribute('inert')).toBe(false);
    });

    it('keeps the place of search and filter on the overview, settings and profile, invisible and out of reach', async () => {
      const app = await signedIn('/settings');
      for (const url of ['/overview', '/settings', '/profile']) {
        await app.go(url);
        for (const part of ['.kc-frame-search', '.kc-frame-filter']) {
          expect(app.element.querySelector(part)?.classList.contains('kc-frame-concealed')).toBe(true);
          expect(app.element.querySelector(part)?.hasAttribute('inert')).toBe(true);
        }
      }
    });

    it('lists Ratio and the memory in the rail and puts profile and settings at its foot', async () => {
      const { element } = await signedIn();
      const hrefs = (selector: string) => Array.from(element.querySelectorAll(selector)).map((link) => link.getAttribute('href'));
      expect(hrefs('.kc-frame-nav-main a')).toEqual(['/ratio', '/memory']);
      expect(hrefs('.kc-frame-nav-foot a')).toEqual(['/profile', '/settings']);
    });

    it('names its own sections to the frame for the house, where the shared pages live then', async () => {
      const { fixture, element } = await signedIn('/settings');
      const frame = fixture.debugElement.query(By.directive(KcAppFrameComponent)).componentInstance as KcAppFrameComponent;
      expect(frame.sharedInHouse()).toBe(true);
      expect(frame.pages().map((page) => `${page.id}: ${page.symbol}`)).toEqual(['main: chat', 'memory: book-open']);
      expect(frame.settingsSections().map((section) => `${section.id}: ${section.path}#${section.fragment}`)).toEqual([
        'connections: /settings#ratio-settings-mcp-client-heading',
        'ai: /settings#ratio-settings-ai-heading',
        'speech: /settings#ratio-settings-speech-heading',
        'preferences: /profile#ratio-profile-preferences-row',
        'security: /profile#ratio-profile-security-heading',
      ]);
      const onPage = frame.settingsSections().filter((section) => section.path === '/settings');
      expect(onPage.filter((section) => element.querySelector(`#${section.fragment}`) === null)).toEqual([]);
    });

    it('shows the picture of the shared profile in the rail once it is known', async () => {
      const app = await signedIn('/settings');
      expect(app.picture.load).toHaveBeenCalled();
      expect(app.element.querySelector('nav img')).toBeNull();
      app.picture.url.set('/api/app-link/source/picture?v=1');
      app.fixture.detectChanges();
      expect(app.element.querySelector('nav img')?.getAttribute('src')).toBe('/api/app-link/source/picture?v=1');
    });

    it('leaves no role attribute on the frame and opens the profile from its link', async () => {
      const app = await signedIn('/settings');
      expect(app.element.querySelector('kc-app-frame')?.getAttribute('role')).toBeNull();
      (app.element.querySelector('#kc-frame-nav-profile') as HTMLAnchorElement).click();
      await app.fixture.whenStable();
      app.fixture.detectChanges();
      expect(app.router.url).toBe('/profile');
      expect(app.element.querySelector('ratio-profile-page kc-appearance-card')).not.toBeNull();
    });

    it('shows the bell left of the sign-out and links the logo to the overview', async () => {
      const app = await signedIn('/settings');
      const actions = app.element.querySelector('.kc-frame-actions') as HTMLElement;
      expect(actions.lastElementChild?.classList.contains('kc-frame-sign-out')).toBe(true);
      expect(actions.querySelector('.kc-frame-bell')).not.toBeNull();
      expect(app.element.querySelector('a.kc-frame-logo')?.getAttribute('href')).toBe('/overview');
    });

    it('marks only the link of the open page with aria-current', async () => {
      const app = await signedIn();
      const current = () => Array.from(app.element.querySelectorAll('nav a[aria-current="page"]')).map((link) => link.id);
      expect(current()).toEqual(['kc-frame-nav-main']);
      await app.go('/memory');
      flushMemory();
      expect(current()).toEqual(['kc-frame-nav-memory']);
      await app.go('/settings');
      expect(current()).toEqual(['kc-frame-nav-settings']);
    });

    it('shows the open security notices above the main page and every other page', async () => {
      const app = await signedIn();
      TestBed.inject(HttpTestingController)
        .expectOne('/api/session/notices')
        .flush({ notices: [{ id: 'a1', kind: 'AiAddressChanged', name: 'Example AI', occurredUtc: '2026-12-18T09:00:00Z' }], further: 0, oldestUtc: null });
      app.fixture.detectChanges();
      expect(app.element.querySelector('#ratio-shell-content > kc-owner-notices:first-child li')).not.toBeNull();
      await app.go('/settings');
      expect(app.element.querySelector('#ratio-shell-content > kc-owner-notices:first-child li')).not.toBeNull();
    });

    it('opens the page of a nav link with a click', async () => {
      const app = await signedIn();
      (app.element.querySelector('#kc-frame-nav-settings') as HTMLAnchorElement).click();
      await app.fixture.whenStable();
      app.fixture.detectChanges();
      expect(app.router.url).toBe('/settings');
      expect(app.element.querySelector('ratio-settings-page')).not.toBeNull();
    });

    it('signs out, tells the other windows and opens the sign-in page', async () => {
      const channel = fakeConversationChannel();
      const app = await mountRatioApp(new FakeSessionState('SignedIn'), '/ratio', [conversationChannelProvider(channel)]);
      (app.element.querySelector('.kc-frame-sign-out') as HTMLButtonElement).click();
      await app.fixture.whenStable();
      app.fixture.detectChanges();
      expect(app.router.url.startsWith('/login')).toBe(true);
      expect(app.element.querySelector('kc-sign-in-card')).not.toBeNull();
      expect(channel.announceSignedOut).toHaveBeenCalledTimes(1);
    });

    it('scrolls the list of the conversations as one page on a phone, without a scroll area for the notices', async () => {
      const app = await signedIn();
      const area = app.element.querySelector('#ratio-shell-content') as HTMLElement;
      const styles = readFileSync(join(process.cwd(), 'src/app/presentation/surface/shell/shell.component.scss'), 'utf8');

      expect(area.classList.contains('shell-main-list')).toBe(true);
      expect(styles).toMatch(
        /@media \(max-width: layout\.\$narrow-breakpoint\) \{\s*\.shell-main-list \{\s*height: auto;\s*overflow: visible;\s*\}\s*\.shell-main-list > kc-owner-notices \{\s*max-height: none;/,
      );
    });

    it('folds the notices above an open conversation into one line on a phone, and only there', async () => {
      const app = await signedIn();
      const line = () => app.element.querySelector('#ratio-notices-toggle') as HTMLButtonElement | null;
      const styles = readFileSync(join(process.cwd(), 'src/app/presentation/surface/shell/shell.component.scss'), 'utf8');
      const [wide, narrow] = styles.split('@media (max-width: layout.$narrow-breakpoint)');
      expect(line()).toBeNull();

      await app.go('/ratio?conversation=current');
      expect(line()?.textContent?.trim()).toBe('auth.notices.title');
      expect(line()?.getAttribute('aria-expanded')).toBe('false');
      expect(line()?.nextElementSibling?.tagName).toBe('KC-OWNER-NOTICES');
      expect(line()?.nextElementSibling?.id).toBe(line()?.getAttribute('aria-controls'));
      line()?.click();
      app.fixture.detectChanges();
      expect(line()?.getAttribute('aria-expanded')).toBe('true');
      line()?.click();
      app.fixture.detectChanges();
      expect(line()?.getAttribute('aria-expanded')).toBe('false');

      expect(wide).toMatch(/\.notices-toggle \{\s*display: none;/);
      expect(narrow).toMatch(/\.notices-toggle:has\(\+ kc-owner-notices > section\) \{\s*display: flex;/);
      expect(narrow).toMatch(
        /&,\s*&:hover:not\(:disabled\),\s*&:focus:not\(:disabled\) \{\s*background-color: var\(--alertWarningBackground\);\s*color: var\(--alertWarningText\);\s*border-color: var\(--alertWarningBorder\);/,
      );
      expect(narrow).toMatch(/\.notices-toggle\[aria-expanded="false"\] \+ kc-owner-notices:has\(> section\) \{\s*display: none;/);

      await app.go('/settings');
      expect(line()).toBeNull();
    });

    it.each(['current', 'c1'])('folds the notices again once they were read and puts the focus into the conversation (%s)', async (conversation) => {
      const app = await signedIn(`/ratio?conversation=${conversation}`);
      const http = TestBed.inject(HttpTestingController);
      document.body.append(app.element);
      http
        .expectOne('/api/session/notices')
        .flush({ notices: [{ id: 'a1', kind: 'AiAddressChanged', name: 'Example AI', occurredUtc: '2026-12-18T09:00:00Z' }], further: 0, oldestUtc: null });
      app.fixture.detectChanges();
      const line = app.element.querySelector('#ratio-notices-toggle') as HTMLButtonElement;
      line.click();
      app.fixture.detectChanges();
      const read = app.element.querySelector('#kc-owner-notices-seen') as HTMLButtonElement;
      read.focus();
      read.click();
      http.expectOne((request) => request.method === 'POST' && request.url.startsWith('/api/session/notices')).flush(null);
      app.fixture.detectChanges();

      expect(line.getAttribute('aria-expanded')).toBe('false');
      expect(document.activeElement?.id).toBe('ratio-chat');
      app.element.remove();
    });

    it('keeps the notices above an open conversation short on a phone, so they need no scroll area of their own', () => {
      const styles = readFileSync(join(process.cwd(), 'src/app/presentation/surface/shell/shell.component.scss'), 'utf8');

      expect(styles).toMatch(
        /\.shell-main-fill:not\(\.shell-main-list\) > kc-owner-notices \{\s*max-height: 30%;\s*font-size: var\(--fontSizeSmall\);\s*::ng-deep \.alert \{\s*gap: var\(--spaceSm\);\s*margin-bottom: var\(--spaceSm\);\s*padding: var\(--spaceSm\) var\(--spaceMd\);/,
      );
    });

    it('links the source code of exactly the running build', () => {
      const shell = readFileSync(join(process.cwd(), 'src/app/presentation/surface/shell/shell.component.ts'), 'utf8');

      expect(shell).toContain('href: toSourceCodeUrl(BUILD_INFO_VALUE.buildKey)');
    });

    it('lets the main page fill the area and the other pages scroll in padded area', async () => {
      const app = await signedIn();
      const area = () => app.element.querySelector('#ratio-shell-content') as HTMLElement;
      expect(area().classList.contains('shell-main-fill')).toBe(true);
      await app.go('/settings');
      expect(area().classList.contains('shell-main-fill')).toBe(false);
    });
  });

  describe('hosted in the client shell', () => {
    it('shows header, nav, footer and the request input when the page is not hosted', async () => {
      const { element } = await signedIn();
      expect(element.querySelector('.kc-frame-header')).not.toBeNull();
      expect(element.querySelector('.kc-frame-nav')).not.toBeNull();
      expect(element.querySelector('.kc-frame-footer')).not.toBeNull();
      expect(element.querySelector('ratio-request-composer')).not.toBeNull();
    });

    it('keeps header, nav and footer when hosted and only leaves out the request input', async () => {
      const app = await hostedApp();
      expect(app.element.querySelector('.kc-frame-header')).not.toBeNull();
      expect(app.element.querySelector('.kc-frame-nav')).not.toBeNull();
      expect(app.element.querySelector('.kc-frame-footer')).not.toBeNull();
      expect(app.element.querySelector('.shell')?.classList.contains('shell-hosted')).toBe(false);
      expect(contentHidden(app)).toBe(false);
      expect(app.element.querySelector('ratio-request-composer')).toBeNull();
      await app.go('/settings');
      expect(app.element.querySelector('ratio-settings-page')).not.toBeNull();
      expect(contentHidden(app)).toBe(true);
    });

    it('keeps the run of the kept-alive main page over a visit to another page when hosted', async () => {
      const app = await hostedApp();
      const before = mainPage(app).componentInstance as MainPageComponent;
      before.runs.set([run('Answered', [], 1)]);
      await app.go('/settings');
      await app.go('/ratio');
      expect(mainPage(app).componentInstance).toBe(before);
      expect(before.runs()[0].id).toBe(RUN_ID);
    });
  });

  describe('the input bar', () => {
    const bar = (app: RatioApp) => app.element.querySelectorAll('ratio-request-composer');
    const room = (app: RatioApp) => app.element.querySelector('main')!.classList.contains('kc-frame-main-bar-space');

    it('stays on every page of the browser, one only, with room below the content', async () => {
      const app = await signedIn();
      for (const url of ['/ratio', '/overview', '/settings', '/profile']) {
        await app.go(url);
        expect(bar(app).length, url).toBe(1);
        expect(bar(app)[0].closest('[hidden]'), url).toBeNull();
        expect(room(app), url).toBe(true);
      }
    });

    it('takes no room and draws no dock inside the client shell', async () => {
      const app = await hostedApp();
      expect(app.element.querySelector('kc-bar-dock')).toBeNull();
      expect(room(app)).toBe(false);
    });

    const send = (app: RatioApp): void => {
      const field = app.element.querySelector('#ratio-chat-input') as HTMLTextAreaElement;
      field.dispatchEvent(beforeInput('insertText', 'Hello'));
      field.value = 'Hello';
      field.dispatchEvent(inputEvent('insertText', 'Hello'));
      app.fixture.detectChanges();
      (app.element.querySelector('.kc-bar-send') as HTMLButtonElement).click();
    };
    const accept = async (app: RatioApp): Promise<void> => {
      TestBed.inject(HttpTestingController).expectOne('/api/runs').flush(run('Answered', [], 1));
      await app.fixture.whenStable();
      app.fixture.detectChanges();
    };

    it('sends from another page into the current conversation and shows it', async () => {
      const app = await signedIn();
      await app.go('/memory');
      flushMemory();
      send(app);
      await accept(app);

      expect(app.router.url).toBe('/ratio?conversation=current');
    });

    it('stays on the settings of the house, where no bar shows, when a request sent before is accepted', async () => {
      const app = await framedApp('/memory');
      send(app);
      await app.go('/settings');
      await accept(app);

      expect(app.router.url).toBe('/settings');
      expect((mainPage(app).componentInstance as MainPageComponent).runs().map(({ id }) => id)).toEqual([RUN_ID]);
    });

    it.each(['/memory', '/profile'])('shows the conversation inside a frame from %s, where the bar stays', async (url) => {
      const app = await framedApp(url);
      send(app);
      await accept(app);

      expect(app.router.url).toBe('/ratio?conversation=current');
    });

    it('shows the conversation from the settings of Ratio alone, where the bar stays', async () => {
      const app = await signedIn('/settings');
      send(app);
      await accept(app);

      expect(app.router.url).toBe('/ratio?conversation=current');
    });
  });

  describe('pages', () => {
    it('loads the memory page and the settings only when they are opened', async () => {
      const app = await signedIn();
      expect(app.element.querySelector('ratio-memory-page')).toBeNull();
      expect(app.element.querySelector('ratio-settings-page')).toBeNull();
      await app.go('/memory');
      expect(app.element.querySelector('ratio-memory-page')).not.toBeNull();
      flushMemory();
    });

    it('opens the settings at a section when a notice on the main page asks for it', async () => {
      const app = await signedIn();
      mainPage(app).triggerEventHandler('openSettings', 'ai');
      await app.fixture.whenStable();
      app.fixture.detectChanges();
      expect(app.router.url).toBe('/settings?section=ai');
      expect(app.element.querySelector('ratio-settings-page')).not.toBeNull();
      expect(app.element.querySelector('#kc-frame-nav-settings')?.getAttribute('aria-current')).toBe('page');
    });

    it('shows the settings at the speech section when the speech hint asks for it', async () => {
      const app = await signedIn();
      TestBed.inject(KC_SPEECH_SETTINGS_OPENER)();
      TestBed.tick();
      await app.fixture.whenStable();
      app.fixture.detectChanges();
      expect(app.router.url).toBe('/settings?section=speech');
      expect(app.element.querySelector('ratio-settings-page')).not.toBeNull();
      expect(app.element.querySelector('#ratio-settings-speech-heading')).not.toBeNull();
    });
  });

  describe('main page kept alive', () => {
    it('keeps the same main page with its draft, run and confirmation card while the memory page is open', async () => {
      const app = await signedIn();
      const before = mainPage(app).componentInstance as MainPageComponent;
      composerOf(app.fixture).draft.set('unsent words');
      before.runs.set([
        run('AwaitingConfirmation', [{ id: 'p1', connectionName: 'Dictor', toolName: 'create_draft', title: null, arguments: '{}', expiresUtc: '2026-12-18T12:00:00Z', earlierCallMayHaveRun: false }], 1),
      ]);
      app.fixture.detectChanges();
      expect(app.element.querySelector('.ratio-confirm-app')).not.toBeNull();

      await app.go('/memory');
      flushMemory();
      expect(app.element.querySelector('ratio-memory-page')).not.toBeNull();
      expect(contentHidden(app)).toBe(true);

      await app.go('/ratio');
      const after = mainPage(app).componentInstance as MainPageComponent;
      expect(after).toBe(before);
      expect(contentHidden(app)).toBe(false);
      expect(app.element.querySelector('ratio-memory-page')).toBeNull();
      expect(composerOf(app.fixture).draft()).toBe('unsent words');
      expect(after.runs()[0].id).toBe(RUN_ID);
      expect(app.element.querySelector('.ratio-confirm-app')).not.toBeNull();
    });

    it('keeps the draft over a visit to the settings and the unsent text stays in the field', async () => {
      const app = await signedIn();
      composerOf(app.fixture).draft.set('still here');
      await app.go('/settings');
      expect(contentHidden(app)).toBe(true);
      await app.go('/ratio');
      expect(composerOf(app.fixture).draft()).toBe('still here');
    });

    it('reads the memory part of a run with a card once when the owner returns from the memory page', async () => {
      const app = await signedIn();
      const http = TestBed.inject(HttpTestingController);
      const page = mainPage(app).componentInstance as MainPageComponent;
      const offered = { ...run('Answered', [], 1), memory: { ...EMPTY_RUN_MEMORY, state: 'Done' as const, offered: [memoryCandidate()] } };
      page.runs.set([offered]);
      app.fixture.detectChanges();

      await app.go('/memory');
      flushMemory();
      http.expectNone((request) => request.url === `/api/runs/${RUN_ID}`);

      await app.go('/ratio');
      http.expectOne((request) => request.url === `/api/runs/${RUN_ID}`).flush({ ...offered, memory: EMPTY_RUN_MEMORY });
      expect(page.runs()[0].memory.offered).toEqual([]);
    });

    it('keeps polling a working run while the main page is hidden and starts no second poll chain on return', async () => {
      const app = await signedIn();
      await app.go('/memory');
      flushMemory();
      await app.go('/ratio');
      vi.useFakeTimers();
      try {
        const http = TestBed.inject(HttpTestingController);
        const field = mainPage(app).nativeElement.querySelector('#ratio-chat-input') as HTMLTextAreaElement;
        field.dispatchEvent(beforeInput('insertText', 'Hello'));
        field.value = 'Hello';
        field.dispatchEvent(inputEvent('insertText', 'Hello'));
        app.fixture.detectChanges();
        (mainPage(app).nativeElement.querySelector('.kc-bar-send') as HTMLButtonElement).click();
        http.expectOne('/api/runs').flush(run('Working', [], 1));
        app.fixture.detectChanges();

        await app.go('/memory');
        flushMemory();

        const poll = () => http.match((request) => request.url === `/api/runs/${RUN_ID}`);
        vi.advanceTimersByTime(1000);
        let requests = poll();
        expect(requests.length).toBe(1);
        requests[0].flush(run('Working', [], 1));

        await app.go('/ratio');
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

  describe('what is missing', () => {
    it('reads it when the main page shows and again after a visit to the settings', async () => {
      const app = await signedIn();
      const http = TestBed.inject(HttpTestingController);
      http.expectOne('/api/readiness').flush({ notices: [{ kind: 'NotConnected', app: 'Dictor' }] });
      app.fixture.detectChanges();
      expect(app.element.querySelector('.ratio-notice-text')?.textContent).toContain('ratio.notice.not-connected');

      await app.go('/settings');
      expect(http.match('/api/readiness')).toHaveLength(0);
      await app.go('/ratio');

      http.expectOne('/api/readiness').flush({ notices: [] });
      app.fixture.detectChanges();
      expect(app.element.querySelector('.ratio-notice-text')).toBeNull();
    });
  });

  describe('a hint that stands', () => {
    afterEach(() => vi.useRealTimers());

    it('goes by itself once the app was connected elsewhere, without a new sign-in, and is then not asked for again', async () => {
      vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval'] });
      const app = await signedIn();
      const http = TestBed.inject(HttpTestingController);
      http.expectOne('/api/readiness').flush({ notices: [{ kind: 'NotConnected', app: 'Auditus' }] });
      TestBed.tick();
      app.fixture.detectChanges();
      vi.advanceTimersByTime(READINESS_RECHECK_MS);
      http.expectOne('/api/readiness').flush(null, { status: 502, statusText: 'Bad Gateway' });
      app.fixture.detectChanges();
      expect(app.element.querySelector('.ratio-notice-text')?.textContent).toContain('ratio.notice.not-connected');

      vi.advanceTimersByTime(READINESS_RECHECK_MS);
      http.expectOne('/api/readiness').flush({ notices: [] });
      TestBed.tick();
      app.fixture.detectChanges();
      expect(app.element.querySelector('.ratio-notice-text')).toBeNull();

      vi.advanceTimersByTime(3 * READINESS_RECHECK_MS);
      http.expectNone('/api/readiness');
    });
  });

  describe('shared settings outline', () => {
    it('listens to the client shell from the main window', async () => {
      const bridge = fakeShellBridge();
      await mountRatioApp(new FakeSessionState('SignedIn'), '/ratio', [...hostedProviders, shellBridgeProvider(bridge)]);
      expect(bridge.listening()).toBe(true);
    });

    it.each(['settings', 'profile'] as const)('goes to the %s page when the shell asks for its section', async (page) => {
      const bridge = fakeShellBridge();
      const app = await mountRatioApp(new FakeSessionState('SignedIn'), '/ratio', [...hostedProviders, shellBridgeProvider(bridge)]);
      bridge.post({ type: 'open', page, section: 'conduct', top: 0 });
      await app.fixture.whenStable();
      app.fixture.detectChanges();
      expect(app.router.url).toBe(`/${page}`);
    });

    it('keeps the memory page when it holds an open editor', async () => {
      const bridge = fakeShellBridge();
      const app = await mountRatioApp(new FakeSessionState('SignedIn'), '/memory', [
        ...hostedProviders,
        shellBridgeProvider(bridge),
        provideSectionOutline(),
      ]);
      const page = app.element.querySelector('ratio-memory-page') as HTMLElement;
      page.appendChild(document.createElement('textarea'));
      bridge.post({ type: 'open', page: 'settings', section: 'conduct', top: 0 });
      await app.fixture.whenStable();
      expect(app.router.url).toBe('/memory');
    });
  });

  describe('sign-out', () => {
    /** How long the library waits for each of the two answers. */
    const ANSWER_LIMIT_MS = 5_000;
    const LOGOUT = '/api/session/logout';
    const SESSION = '/api/session';
    const request = (url: string) => TestBed.inject(HttpTestingController).expectOne(url);
    const passes = (ms: number) => vi.advanceTimersByTimeAsync(ms);
    const down = { status: 503, statusText: 'x' };
    const unclear: [string, () => Promise<unknown>][] = [
      [
        'the server is silent',
        async () => {
          await passes(ANSWER_LIMIT_MS);
          await passes(ANSWER_LIMIT_MS);
        },
      ],
      [
        'the server refuses it',
        async () => {
          request(LOGOUT).flush(null, down);
          request(SESSION).flush(sessionState('SignedIn'));
        },
      ],
      [
        'neither the sign-out nor the state after it gets through',
        async () => {
          request(LOGOUT).flush(null, down);
          request(SESSION).flush(null, down);
        },
      ],
    ];
    const signOutButton = (app: RatioApp) => app.element.querySelector('.kc-frame-sign-out') as HTMLButtonElement;
    const signedInAtServer = async () => {
      const channel = fakeConversationChannel();
      const mounting = mountRatioApp(new FakeSessionState(), '/overview', [
        conversationChannelProvider(channel),
        { provide: SessionStateService, useClass: SessionStateService },
      ]);
      await vi.waitFor(() => request(SESSION).flush(sessionState('SignedIn')));
      const app = await mounting;
      const showError = vi.spyOn(TestBed.inject(ToastService), 'showError');
      const forget = vi.spyOn(TestBed.inject(ConversationsStore), 'reset');
      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval'] });
      return { app, channel, showError, forget };
    };
    afterEach(() => vi.useRealTimers());

    it.each(unclear)('says so, keeps the page usable and signs out at the next click when %s', async (_name, answer) => {
      const { app, channel, showError, forget } = await signedInAtServer();
      signOutButton(app).click();
      app.fixture.detectChanges();
      expect(signOutButton(app).disabled).toBe(true);
      await answer();
      app.fixture.detectChanges();

      expect(showError).toHaveBeenCalledExactlyOnceWith(TestBed.inject(TranslateService).instant('ratio.sign-out.failed'));
      expect(forget).not.toHaveBeenCalled();
      expect(channel.announceSignedOut).not.toHaveBeenCalled();
      expect(signOutButton(app).disabled).toBe(false);
      vi.useRealTimers();
      await app.router.navigateByUrl('/profile');
      expect(app.router.url).toBe('/profile');

      [LOGOUT, SESSION].forEach((url) => TestBed.inject(HttpTestingController).match(url));
      signOutButton(app).click();
      request(LOGOUT).flush(null);
      request(SESSION).flush(sessionState('SignedOut'));
      await vi.waitFor(() => expect(app.router.url).toMatch(/^\/login/));
      expect(showError).toHaveBeenCalledOnce();
      expect(forget).toHaveBeenCalled();
      expect(channel.announceSignedOut).toHaveBeenCalledOnce();
    });

    it('believes a confirmed sign-out although the state after it cannot be read', async () => {
      const { app, channel, showError, forget } = await signedInAtServer();
      vi.useRealTimers();
      signOutButton(app).click();
      request(LOGOUT).flush(null);
      request(SESSION).flush(null, down);

      await vi.waitFor(() => expect(app.router.url).toMatch(/^\/login/));
      expect(showError).not.toHaveBeenCalled();
      expect(forget).toHaveBeenCalled();
      expect(channel.announceSignedOut).toHaveBeenCalledOnce();
    });

    it('disables the button while the sign-out runs', async () => {
      const app = await signedIn();
      const shell = app.fixture.debugElement.query(By.directive(ShellComponent)).componentInstance as { signingOut: WritableSignal<boolean> };
      shell.signingOut.set(true);
      app.fixture.detectChanges();
      expect((app.element.querySelector('.kc-frame-sign-out') as HTMLButtonElement).disabled).toBe(true);
    });
  });
});
