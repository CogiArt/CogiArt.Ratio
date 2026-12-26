// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { SettingsPageComponent } from './settings-page.component';

const LIBRARY_CARDS: readonly string[] = [
  'kc-llm-settings-section',
  'kc-app-link-source-card',
  'kc-mcp-client-connections-card',
  'kc-mcp-client-audit-card',
];

describe('SettingsPageComponent', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [SettingsPageComponent], providers: [...ratioTestProviders(), provideRouter([])] });
  });

  it('renders the library cards in their sections', () => {
    const fixture = TestBed.createComponent(SettingsPageComponent);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    for (const card of LIBRARY_CARDS) {
      expect(element.querySelector(card), card).not.toBeNull();
    }
    expect(element.querySelectorAll('kc-section-header h2').length).toBe(5);
  });

  it('is the shared outline: theme, language and sign-in are in the profile, everything else is the own section', () => {
    const fixture = TestBed.createComponent(SettingsPageComponent);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('#kc-section-all a')?.getAttribute('href')).toBe('/profile');
    expect(element.querySelector('#kc-section-conduct kc-llm-settings-section')).not.toBeNull();
    expect(element.querySelector('kc-totp-card, kc-sign-in-log-card')).toBeNull();
    expect(element.querySelector('kc-appearance-card')).toBeNull();
  });

  it('shows the name of the connected apps once: on the card, with the section’s heading only read out', () => {
    const fixture = TestBed.createComponent(SettingsPageComponent);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('#ratio-settings-mcp-client-heading')!.classList).toContain('sr-only');
    expect(element.querySelector('#ratio-settings-ai-heading')!.classList).not.toContain('sr-only');
  });

  it('puts the one message about a speech outage above the speech cards', () => {
    const fixture = TestBed.createComponent(SettingsPageComponent);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    const message = element.querySelector('kc-speech-outage') as HTMLElement;
    const row = element.querySelector('#ratio-settings-speech-row') as HTMLElement;
    expect(message.compareDocumentPosition(row) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it('brings the speech section into view when the speech hint opens it', () => {
    const scrolled: string[] = [];
    const original = HTMLElement.prototype.scrollIntoView;
    HTMLElement.prototype.scrollIntoView = function (this: HTMLElement) {
      scrolled.push(this.id);
    };
    try {
      const fixture = TestBed.createComponent(SettingsPageComponent);
      fixture.componentRef.setInput('section', 'speech');
      fixture.detectChanges();
      TestBed.tick();

      expect(scrolled).toEqual(['ratio-settings-speech-heading']);
    } finally {
      HTMLElement.prototype.scrollIntoView = original;
    }
  });

  it('brings the section a notice leads to into view', () => {
    const scrolled: string[] = [];
    const original = HTMLElement.prototype.scrollIntoView;
    HTMLElement.prototype.scrollIntoView = function (this: HTMLElement) {
      scrolled.push(this.id);
    };
    try {
      const fixture = TestBed.createComponent(SettingsPageComponent);
      fixture.componentRef.setInput('section', 'mcp-client');
      fixture.detectChanges();
      TestBed.tick();

      expect(scrolled).toEqual(['ratio-settings-mcp-client-heading']);
    } finally {
      HTMLElement.prototype.scrollIntoView = original;
    }
  });

  it('leaves to the frame’s shared page what the house carries, and keeps what only Ratio has', () => {
    TestBed.configureTestingModule({ providers: [{ provide: KC_FRAME_OUTSIDE, useValue: { report: () => undefined, onAction: () => () => undefined, othersUnsaved: () => false, toast: () => undefined, confirm: () => Promise.resolve() } }] });
    const fixture = TestBed.createComponent(SettingsPageComponent);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('kc-speech-settings-card, kc-speech-glossary-card')).toBeNull();
    expect(element.querySelector('kc-speech-microphone-test-card')).not.toBeNull();
    expect(element.querySelector('kc-speech-voice-card')).not.toBeNull();
  });
});
