// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The writes of the framed connections card: each command calls its own route, and a switched off connection is not checked. */
import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { FramedConnectionsCardComponent } from './framed-connections-card.component';

describe('the connections card inside a frame', () => {
  let fixture: ComponentFixture<FramedConnectionsCardComponent>;
  let http: HttpTestingController;

  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const press = (selector: string): void => {
    element().querySelector<HTMLButtonElement>(selector)!.click();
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
    fixture = TestBed.createComponent(FramedConnectionsCardComponent);
    http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    answer('GET', '/mcp-client/connections', connection(enabled));
  };

  it.each([
    ['.connection-test', '/mcp-client/connections/c1/test'],
    ['.connection-off', '/connections/c1/switch-off'],
  ])('sends %s to its route and reads the list again', (button, route) => {
    render(true);

    press(button);

    answer('POST', route);
    answer('GET', '/mcp-client/connections', connection(true));
  });

  it('shows the tools, switches one off and reads them again', () => {
    render(true);
    press('.connection-tools');
    answer('GET', '/c1/tools', tools);

    press('.tool-off');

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
