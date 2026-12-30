// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The writes of the framed connections card: each command calls its own route, and a switched off connection is not checked. */
import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import texts from '../../../../i18n/en.json';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { FramedConnectionsCardComponent } from './framed-connections-card.component';

describe('the connections card inside a frame', () => {
  let fixture: ComponentFixture<FramedConnectionsCardComponent>;
  let http: HttpTestingController;

  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const press = (selector: string): void => {
    element().querySelector<HTMLButtonElement>(selector)!.click();
    TestBed.tick();
    fixture.detectChanges();
  };
  const answer = (method: string, end: string, body: unknown = null): void => {
    const requests = http.match((request) => request.method === method && request.url.endsWith(end));
    expect(requests.length).toBe(1);
    requests[0].flush(body as never);
    fixture.detectChanges();
  };
  const connection = (enabled: boolean): unknown => [{ id: 'c1', name: 'Calendar', enabled, lastStatus: 'Ok' }];
  const tools = [{ id: 't1', name: 'list_events', title: null, policy: 'Allowed' }];

  const render = (enabled: boolean): void => {
    TestBed.configureTestingModule({ imports: [FramedConnectionsCardComponent], providers: [...ratioTestProviders()] });
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', texts);
    translate.use('en');
    fixture = TestBed.createComponent(FramedConnectionsCardComponent);
    document.body.append(element());
    http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    answer('GET', '/mcp-client/connections', connection(enabled));
  };

  afterEach(() => element().remove());

  it.each([
    ['.connection-refresh', '/mcp-client/connections/c1/tools/refresh'],
    ['.connection-test', '/mcp-client/connections/c1/test'],
  ])('sends %s to its route and reads the list again', (button, route) => {
    render(true);
    press('.connection-tools');
    answer('GET', '/c1/tools', tools);

    press(button);

    answer('POST', route);
    answer('GET', '/mcp-client/connections', connection(true));
  });

  it('asks before it switches a connection off, with the focus on cancel', () => {
    render(true);

    press('.connection-off');

    http.expectNone((request) => request.method === 'POST');
    expect(element().querySelector('.switch-off-question')!.textContent).toContain('Switch off Calendar? You can switch it on again only on Ratio’s own page.');
    expect(document.activeElement).toBe(element().querySelector('.switch-off-cancel'));

    press('.switch-off-confirm');

    answer('POST', '/connections/c1/switch-off');
    answer('GET', '/mcp-client/connections', connection(false));
    expect(element().querySelector('.switch-off-question')).toBeNull();
    expect(document.activeElement).toBe(element().querySelector('.connection-tools'));
  });

  it.each([
    ['.connection-off', 'the button'],
    ['.tool-off', 'the button'],
    ['.connection-off', 'Escape'],
  ])('writes nothing when the question of %s is cancelled with %s', (command, way) => {
    render(true);
    press('.connection-tools');
    answer('GET', '/c1/tools', tools);
    press(command);

    if (way === 'Escape') {
      element().querySelector('.switch-off-cancel')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      TestBed.tick();
      fixture.detectChanges();
    } else {
      press('.switch-off-cancel');
    }

    http.expectNone(() => true);
    expect(element().querySelector('.switch-off-question')).toBeNull();
    expect(document.activeElement).toBe(element().querySelector(command));
  });

  it('shows the tools, switches one off and reads them again', () => {
    render(true);
    press('.connection-tools');
    answer('GET', '/c1/tools', tools);

    press('.tool-off');
    http.expectNone((request) => request.method === 'POST');
    expect(element().querySelector('[data-tool] .switch-off-question')!.textContent).toContain('Switch off list_events?');
    press('.switch-off-confirm');

    answer('POST', '/connections/tools/t1/switch-off');
    answer('GET', '/mcp-client/connections', connection(true));
    answer('GET', '/c1/tools', tools);
    press('.connection-refresh');
    answer('POST', '/c1/tools/refresh');
  });

  it('neither checks nor reads again a switched off connection', () => {
    render(false);
    press('.connection-tools');
    answer('GET', '/c1/tools', tools);

    expect(element().querySelector('.connection-test')).toBeNull();
    expect(element().querySelector('.connection-off')).toBeNull();
    expect(element().querySelector('.connection-refresh')).toBeNull();
  });
});
