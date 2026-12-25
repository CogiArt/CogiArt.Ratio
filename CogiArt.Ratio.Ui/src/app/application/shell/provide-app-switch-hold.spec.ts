// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { KcUnsavedInputService } from '@cogiart/common/core';
import { KC_HELD_ON_APP_SWITCH } from '@cogiart/common/frame';
import { appConfig } from '../../app.config';
import { RequestComposerComponent } from '../../presentation/shared/request-composer/request-composer.component';
import { beforeInput, inputEvent } from '../../testing/input-events.testing';
import { ratioTestProviders } from '../../testing/ratio-test-providers.testing';
import { provideAppSwitchHold } from './provide-app-switch-hold';

describe('what the composer holds when another app is opened', () => {
  let fixture: ComponentFixture<RequestComposerComponent>;
  const held = (): boolean => TestBed.inject(KC_HELD_ON_APP_SWITCH)();

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [RequestComposerComponent],
      providers: [...ratioTestProviders(), provideRouter([]), provideAppSwitchHold()],
    });
    fixture = TestBed.createComponent(RequestComposerComponent);
    fixture.detectChanges();
  });

  it('is nothing in an empty composer', () => {
    expect(held()).toBe(false);
  });

  it('is the typed text, which a change of the page does not lose', () => {
    const field = (fixture.nativeElement as HTMLElement).querySelector('#ratio-chat-input') as HTMLTextAreaElement;
    field.dispatchEvent(beforeInput('insertText', 'unsent words'));
    field.value += 'unsent words';
    field.dispatchEvent(inputEvent('insertText', 'unsent words'));
    fixture.detectChanges();

    expect(held()).toBe(true);
    expect(TestBed.inject(KcUnsavedInputService).state()).toBeNull();
  });

  it('is a running recording', () => {
    Object.defineProperty(fixture.componentInstance.speech, 'phase', { value: signal('recording') });

    expect(held()).toBe(true);
  });

  it('is provided by the app', () => {
    const tokens = appConfig.providers.flat().map((provider) => (provider as { provide?: unknown }).provide);

    expect(tokens).toContain(KC_HELD_ON_APP_SWITCH);
  });
});
