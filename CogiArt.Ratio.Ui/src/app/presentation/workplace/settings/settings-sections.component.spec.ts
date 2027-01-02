// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { SettingsPageComponent } from './settings-page.component';

describe('the sections of the settings page', () => {
  let fixture: ComponentFixture<SettingsPageComponent>;

  const render = (framed: boolean): void => {
    TestBed.configureTestingModule({
      imports: [SettingsPageComponent],
      providers: [...ratioTestProviders(), provideRouter([]), ...(framed ? [{ provide: KC_FRAME_OUTSIDE, useValue: { ownAddress: 'http://own.example', report: () => undefined, onAction: () => () => undefined, othersUnsaved: () => false, toast: () => undefined, confirm: () => Promise.resolve() } }] : [])],
    });
    fixture = TestBed.createComponent(SettingsPageComponent);
    fixture.detectChanges();
  };

  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const headers = (): HTMLButtonElement[] => [...element().querySelectorAll<HTMLButtonElement>('.kc-sections-block kc-section-header button')];
  const names = (): string[] => headers().map((header) => header.textContent!.trim());

  // Every card is a cell of the shared grid: no class that gives one of them its own width or margin.
  const ownMeasures = (): string[] =>
    [...element().querySelectorAll('.container-profilline > *')]
      .filter((card) => !card.classList.contains('container-setting-small') || card.hasAttribute('style') || ['first', 'container-profile-small', 'container-profile-login-margin'].some((name) => card.classList.contains(name)))
      .map((card) => card.id || card.tagName);

  it.each([[false], [true]])('lets no card of a row set its own width or margin (framed: %s)', (framed) => {
    render(framed);

    expect(element().querySelectorAll('.container-profilline > *').length).toBeGreaterThan(3);
    expect(ownMeasures()).toEqual([]);
  });

  it('folds every section, closes all from the title and opens the one a link names first', () => {
    render(false);
    expect(headers().map((header) => header.getAttribute('aria-expanded'))).toEqual(['true', 'true', 'true']);

    element().querySelector<HTMLButtonElement>('button.collapse-all')!.click();
    fixture.detectChanges();
    expect(element().querySelector('#ratio-settings-speech-body')!.hasAttribute('hidden')).toBe(true);
    fixture.componentRef.setInput('section', 'speech');
    fixture.detectChanges();
    TestBed.tick();
    fixture.detectChanges();

    expect(element().querySelector('#ratio-settings-speech-body')!.hasAttribute('hidden')).toBe(false);
    expect(element().querySelector('#ratio-settings-ai-body')!.hasAttribute('hidden')).toBe(true);
  });

  it('inside a frame names the sections for what they hold and lists the connections with the commands that can only switch off', () => {
    render(true);
    TestBed.inject(HttpTestingController)
      .match((request) => request.method === 'GET' && request.url.endsWith('/mcp-client/connections'))
      .forEach((request) => request.flush([{ id: 'c1', name: 'Calendar', enabled: true, lastStatus: 'Ok', toolCounts: { new: 0, changed: 0 }, displaySuffix: 'wxyz', baseUrl: 'http://calendar.example' }]));
    fixture.detectChanges();
    const card = element().querySelector<HTMLElement>('#ratio-framed-connections-card')!;
    const opened = vi.spyOn(window, 'open').mockReturnValue(null);

    expect(names().length).toBe(3);
    expect(element().querySelector('#ratio-settings-mcp-client-heading')!.textContent).toContain('mcp-client-framed');
    expect(card.querySelector('.connection-name')!.textContent).toBe('Calendar');
    expect(card.textContent).not.toContain('wxyz');
    expect(card.textContent).not.toContain('calendar.example');
    expect(card.querySelectorAll('.connection-commands button').length).toBe(4);
    expect(card.querySelector('kc-own-page-note')).toBeNull();
    card.querySelector<HTMLButtonElement>('.connection-menu')!.click();
    expect(opened).toHaveBeenCalledWith('http://own.example/settings?section=mcp-client&connection=c1', '_blank', 'noopener,noreferrer');
    card.querySelector<HTMLButtonElement>('#ratio-framed-connections-add')!.click();
    expect(opened).toHaveBeenLastCalledWith('http://own.example/settings', '_blank', 'noopener,noreferrer');
    expect(element().querySelector('input[type=password]')).toBeNull();
    opened.mockRestore();
  });

  it('inside a frame reads the record of tool calls again after a switch-off', () => {
    render(true);
    const http = TestBed.inject(HttpTestingController);
    const records = (): number => http.match((request) => request.method === 'GET' && request.url.includes('/mcp-client/audit')).length;
    const press = (selector: string): void => {
      element().querySelector<HTMLButtonElement>(`#ratio-framed-connections-card ${selector}`)!.click();
      fixture.detectChanges();
    };
    http
      .match((request) => request.method === 'GET' && request.url.endsWith('/mcp-client/connections'))
      .forEach((request) => request.flush([{ id: 'c1', name: 'Calendar', enabled: true, lastStatus: 'Ok', toolCounts: { new: 0, changed: 0 } }]));
    fixture.detectChanges();
    expect(records()).toBe(1);

    press('.connection-off');
    press('.switch-off-confirm');
    expect(records()).toBe(0);
    http.expectOne((request) => request.method === 'POST' && request.url.endsWith('/connections/c1/switch-off')).flush(null);
    fixture.detectChanges();

    expect(records()).toBe(1);
  });

  const records = (): number =>
    TestBed.inject(HttpTestingController).match((request) => request.method === 'GET' && request.url.includes('/mcp-client/audit')).length;
  const listRead = (): void => {
    TestBed.inject(HttpTestingController)
      .match((request) => request.method === 'GET' && request.url.endsWith('/mcp-client/connections'))
      .forEach((request) => request.flush([{ id: 'c1', name: 'Calendar', enabled: true, lastStatus: 'Ok', baseUrl: 'http://calendar.example', toolCounts: { new: 0, changed: 0, allowed: 0, confirm: 0, off: 0, gone: 0, unusable: 0 }, scopesSeen: null }]));
    fixture.detectChanges();
    TestBed.tick();
  };
  const press = (selector: string): void => {
    element().querySelector<HTMLButtonElement>(selector)!.click();
    fixture.detectChanges();
  };
  it('inside a frame leaves the record of tool calls in place when it reads it again', () => {
    render(true);
    listRead();
    const record = element().querySelector('kc-mcp-client-audit-card');

    press('#ratio-framed-connections-card .connection-off');
    press('#ratio-framed-connections-card .switch-off-confirm');
    TestBed.inject(HttpTestingController)
      .expectOne((request) => request.method === 'POST' && request.url.endsWith('/connections/c1/switch-off'))
      .flush(null);
    fixture.detectChanges();

    expect(element().querySelector('kc-mcp-client-audit-card')).toBe(record);
  });


  const check = (status: number): void => {
    TestBed.inject(HttpTestingController)
      .expectOne((request) => request.method === 'POST' && request.url.endsWith('/c1/test'))
      .flush({ status: 'Ok', durationMs: 1 }, { status, statusText: 'x' });
    fixture.detectChanges();
    TestBed.tick();
  };

  it.each([[200], [500]])('inside a frame reads the record of tool calls again after a check answered with %s', (status) => {
    render(true);
    listRead();
    expect(records()).toBe(1);

    press('#ratio-framed-connections-card .connection-test');
    expect(records()).toBe(0);
    check(status);

    expect(records()).toBe(1);
  });

  it('on its own page reads the record of tool calls again after a check', () => {
    render(false);
    TestBed.inject(HttpTestingController)
      .match((request) => request.url.endsWith('/mcp-client/settings'))
      .forEach((request) => request.flush({ allowedHttpsHosts: [], callDeadlineSeconds: 30, maxToolCallsPerRun: 20, maxConnections: 10, plainHttpAllowed: true }));
    listRead();
    expect(records()).toBe(1);
    const record = element().querySelector('kc-mcp-client-audit-card');

    press('kc-mcp-client-connections-card .connection-test');
    expect(records()).toBe(0);
    check(200);
    listRead();

    expect(records()).toBe(1);
    expect(element().querySelector('kc-mcp-client-audit-card')).toBe(record);
  });
});
