// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationInitStatus, Component, inject, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router, withNavigationErrorHandler } from '@angular/router';
import { KcUnsavedInputService } from '@cogiart/common/core';
import { KcLeaveAnswerService } from '@cogiart/common/frame/leave-guard/kc-leave-answer.service';
import { KC_PAGE_LOADER } from '@cogiart/common/reload';
import { appConfig } from '../../app.config';
import { RequestComposerComponent } from '../../presentation/shared/request-composer/request-composer.component';
import { beforeInput, inputEvent } from '../../testing/input-events.testing';
import { ratioTestProviders } from '../../testing/ratio-test-providers.testing';
import { provideSectionOutline } from './provide-section-outline';
import { ratioReloadOnChunkError } from './reload-on-chunk-error.helper';

const ORIGIN = 'https://app.example.com';
const failing = () => Promise.reject(new TypeError(`Failed to fetch dynamically imported module: ${ORIGIN}/chunk-OLD.js`));

@Component({ template: '' })
class PageComponent {}

describe('reload after an update and the work in the composer', () => {
  let assign: ReturnType<typeof vi.fn<(url: string) => void>>;
  const loader = () => ({
    provide: KC_PAGE_LOADER,
    useValue: { origin: ORIGIN, baseUri: `${ORIGIN}/`, assign, reachable: () => Promise.resolve(true) },
  });

  const notice = () => document.body.querySelector<HTMLElement>('kc-reload-notice');

  const fail = async (url = '/settings'): Promise<void> => {
    await TestBed.inject(Router)
      .navigateByUrl(url)
      .catch((error: unknown) => error);
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();
  };

  beforeEach(() => {
    assign = vi.fn<(url: string) => void>();
    sessionStorage.clear();
  });

  afterEach(() => document.body.querySelectorAll('kc-reload-notice').forEach((element) => element.remove()));

  describe('with the composer', () => {
    let fixture: ComponentFixture<RequestComposerComponent>;

    beforeEach(() => {
      TestBed.configureTestingModule({
        imports: [RequestComposerComponent],
        providers: [
          ...ratioTestProviders(),
          provideSectionOutline(),
          provideRouter(
            [
              { path: '', component: PageComponent },
              { path: 'settings', loadComponent: failing },
            ],
            withNavigationErrorHandler(ratioReloadOnChunkError),
          ),
          loader(),
        ],
      });
      fixture = TestBed.createComponent(RequestComposerComponent);
      fixture.detectChanges();
    });

    const type = (text: string): void => {
      const field = (fixture.nativeElement as HTMLElement).querySelector('#ratio-chat-input') as HTMLTextAreaElement;
      field.dispatchEvent(beforeInput('insertText', text));
      field.value += text;
      field.dispatchEvent(inputEvent('insertText', text));
      fixture.detectChanges();
    };

    it('loads by itself while the composer holds nothing', async () => {
      await fail();

      expect(assign).toHaveBeenCalledExactlyOnceWith(`${ORIGIN}/settings`);
      expect(notice()).toBeNull();
    });

    it('shows the message instead while the input line holds text', async () => {
      type('unsent words');

      await fail();

      expect(assign).not.toHaveBeenCalled();
      expect(notice()?.textContent).toContain('reload.unsaved');
    });

    it('shows the message instead while a question is on its way', async () => {
      fixture.componentRef.setInput('busy', true);

      await fail();

      expect(assign).not.toHaveBeenCalled();
      expect(notice()).not.toBeNull();
    });

    it('shows the message instead while a recording runs', async () => {
      Object.defineProperty(fixture.componentInstance.speech, 'phase', { value: signal('recording') });

      await fail();

      expect(assign).not.toHaveBeenCalled();
      expect(notice()).not.toBeNull();
    });

    it('does not count the text for the leave guard, the section jump or the closing of the window', async () => {
      type('unsent words');

      expect(TestBed.inject(KcUnsavedInputService).state()).toBeNull();
      await fail();
      expect(TestBed.inject(KcUnsavedInputService).state()).toBeNull();
    });

    it('does not take a discard given for another page as one for the text', async () => {
      const router = TestBed.inject(Router);
      router.resetConfig([
        { path: '', component: PageComponent, canDeactivate: [() => (inject(KcLeaveAnswerService).remember(), true)] },
        { path: 'settings', loadComponent: failing },
      ]);
      await router.navigateByUrl('/');
      type('unsent words');

      await fail();

      expect(assign).not.toHaveBeenCalled();
      expect(notice()).not.toBeNull();
    });
  });

  it('is what the app does when a page cannot be loaded', async () => {
    TestBed.configureTestingModule({ providers: [...appConfig.providers, provideHttpClientTesting(), loader()] });
    await TestBed.inject(ApplicationInitStatus).donePromise;
    TestBed.inject(Router).resetConfig([{ path: 'settings', loadComponent: failing }]);

    await fail();

    expect(assign).toHaveBeenCalledExactlyOnceWith(`${ORIGIN}/settings`);
  });
});
