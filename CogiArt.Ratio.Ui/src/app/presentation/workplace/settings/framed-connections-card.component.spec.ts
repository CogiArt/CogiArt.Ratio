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
  /** A browser takes the focus from a button that gets disabled; the test environment does not. */
  const loseFocus = (): void => (document.activeElement as HTMLElement).blur();
  const connection = (enabled: boolean, changed = 0): unknown => [
    { id: 'c1', name: 'Calendar', enabled, lastStatus: 'Ok', toolCounts: { new: 0, changed } },
  ];
  const tools = [{ id: 't1', name: 'list_events', title: null, policy: 'Allowed' }];

  const render = (enabled: boolean, changed = 0): void => {
    TestBed.configureTestingModule({ imports: [FramedConnectionsCardComponent], providers: [...ratioTestProviders()] });
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', texts);
    translate.use('en');
    fixture = TestBed.createComponent(FramedConnectionsCardComponent);
    document.body.append(element());
    http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    answer('GET', '/mcp-client/connections', connection(enabled, changed));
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

  it.each([
    ['.connection-refresh', '/mcp-client/connections/c1/tools/refresh'],
    ['.connection-test', '/mcp-client/connections/c1/test'],
  ])('gives the focus back to %s, also with a question open, and Escape still closes it', (button, route) => {
    render(true);
    press('.connection-tools');
    answer('GET', '/c1/tools', tools);
    press('.connection-off');
    press(button);
    loseFocus();

    answer('POST', route);
    TestBed.tick();
    answer('GET', '/mcp-client/connections', connection(true));

    const command = element().querySelector(button)!;
    expect(document.activeElement).toBe(command);
    expect(element().querySelector('.switch-off-question')).not.toBeNull();
    command.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    TestBed.tick();
    fixture.detectChanges();
    expect(element().querySelector('.switch-off-question')).toBeNull();
    expect(document.activeElement).toBe(element().querySelector('.connection-off'));
  });

  it.each([
    ['the list shows the connection off', '.connection-test', '/c1/test', false, tools],
    ['the tools cannot be read', '.connection-refresh', '/c1/tools/refresh', true, null],
  ])('gives the focus to the tools command when the command is gone because %s', (_, button, route, enabled, shown) => {
    render(true);
    press('.connection-tools');
    answer('GET', '/c1/tools', tools);
    element().querySelector<HTMLElement>(button)!.focus();
    press(button);
    answer('POST', route);
    TestBed.tick();
    expect(document.activeElement).toBe(element().querySelector(button));

    answer('GET', '/mcp-client/connections', connection(enabled));
    answer('GET', '/c1/tools', shown);
    TestBed.tick();

    expect(element().querySelector(button)).toBeNull();
    expect(document.activeElement).toBe(element().querySelector('.connection-tools'));
  });

  it('says in the card which tool waits, and only then', () => {
    render(true, 1);

    answer('GET', '/c1/tools', [
      { id: 't2', name: 'get_weather', title: null, state: 'Changed', policy: 'Allowed' },
      { id: 't3', name: 'old_tool', title: null, state: 'Changed', policy: 'Off' },
    ]);

    const said = element().querySelector('.connection-waiting')!.textContent;
    expect(said).toContain('The weather tool of Calendar waits for your approval.');
    expect(said).not.toContain('old_tool');
  });

  it('leaves the focus where the owner put it during a check', () => {
    render(true);
    press('.connection-test');
    element().querySelector<HTMLElement>('.connection-tools')!.focus();

    answer('POST', '/c1/test');
    TestBed.tick();

    expect(document.activeElement).toBe(element().querySelector('.connection-tools'));
  });

  it('drops the question when its connection turns out to be off already', () => {
    render(true);
    press('.connection-off');
    press('.connection-test');
    answer('POST', '/c1/test');

    answer('GET', '/mcp-client/connections', connection(false));
    TestBed.tick();

    expect(element().querySelector('.switch-off-question')).toBeNull();
    expect(document.activeElement).toBe(element().querySelector('.connection-tools'));
  });

  it('drops the question when its tool turns out to be off already', () => {
    render(true);
    press('.connection-tools');
    answer('GET', '/c1/tools', tools);
    press('.tool-off');
    press('.connection-test');
    answer('POST', '/c1/test');

    answer('GET', '/c1/tools', [{ ...tools[0], policy: 'Off' }]);

    expect(element().querySelector('.switch-off-question')).toBeNull();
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

  const two = [
    { id: 'c1', name: 'Calendar', enabled: true, lastStatus: 'Ok', toolCounts: { new: 0, changed: 0 } },
    { id: 'c2', name: 'Notebook', enabled: true, lastStatus: 'Ok', toolCounts: { new: 0, changed: 0 } },
  ];
  /** A scrolling area around the card (with one that only may scroll in between), and a tools command of the second connection whose place the given layout decides. */
  const placed = (top: () => number): HTMLElement => {
    TestBed.configureTestingModule({ imports: [FramedConnectionsCardComponent], providers: [...ratioTestProviders()] });
    fixture = TestBed.createComponent(FramedConnectionsCardComponent);
    const area = document.createElement('div');
    area.style.overflowY = 'auto';
    Object.defineProperties(area, { scrollTop: { writable: true, value: 600 }, scrollHeight: { value: 2000 }, clientHeight: { value: 900 } });
    const inner = document.createElement('div');
    inner.style.overflowY = 'auto';
    inner.append(element());
    area.append(inner);
    document.body.append(area);
    http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    answer('GET', '/mcp-client/connections', two);
    press('[data-connection="c1"] .connection-tools');
    answer('GET', '/c1/tools', tools);
    element().querySelector<HTMLElement>('[data-connection="c2"] .connection-tools')!.getBoundingClientRect = () => ({ top: top() }) as DOMRect;
    return area;
  };
  const listOf = (id: string): boolean => element().querySelector(`[data-connection="${id}"] .connection-tool-list`) !== null;

  it('keeps the pressed command in its place when a list above it closes', () => {
    const area = placed(() => (listOf('c1') ? 500 : 200));

    press('[data-connection="c2"] .connection-tools');
    TestBed.tick();

    expect(area.scrollTop).toBe(300);
    area.remove();
  });

  it('leaves the place alone when the pressed command is gone by the time the list is there', () => {
    const area = placed(() => (listOf('c1') ? 500 : listOf('c2') ? 550 : 500));
    press('[data-connection="c2"] .connection-tools');
    TestBed.tick();
    element().querySelector('[data-connection="c2"] .connection-tools')!.remove();

    answer('GET', '/c2/tools', tools);
    TestBed.tick();

    expect(area.scrollTop).toBe(600);
    area.remove();
  });

  it('lets a held Enter press no command', () => {
    render(true);
    const held = new KeyboardEvent('keydown', { key: 'Enter', repeat: true, bubbles: true, cancelable: true });

    element().querySelector('.connection-test')!.dispatchEvent(held);

    expect(held.defaultPrevented).toBe(true);
  });

  it.each([
    ['corrects the place again once the new list is there', false, 650],
    ['leaves the place alone once the owner has scrolled', true, 40],
  ])('%s', (_, scrolls, expected) => {
    const area = placed(() => (listOf('c1') ? 500 : listOf('c2') ? 550 : 500));
    press('[data-connection="c2"] .connection-tools');
    TestBed.tick();
    if (scrolls) area.scrollTop = 40;

    answer('GET', '/c2/tools', tools);
    TestBed.tick();

    expect(area.scrollTop).toBe(expected);
    area.remove();
  });


  it('keeps the commands reachable during a check, so Escape still closes the question, and starts no second write', () => {
    render(true);
    press('.connection-tools');
    answer('GET', '/c1/tools', tools);
    press('.connection-off');
    const test = element().querySelector<HTMLButtonElement>('.connection-test')!;
    test.focus();
    press('.connection-test');

    for (const selector of ['.connection-test', '.connection-off', '.connection-refresh', '.tool-off']) {
      const command = element().querySelector<HTMLButtonElement>(selector)!;
      expect(command.disabled, selector).toBe(false);
      expect(command.getAttribute('aria-disabled'), selector).toBe('true');
    }
    test.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    TestBed.tick();
    fixture.detectChanges();
    expect(element().querySelector('.switch-off-question')).toBeNull();
    press('.connection-off');
    press('.tool-off');
    press('.connection-refresh');
    press('.connection-test');

    expect(element().querySelector('.switch-off-question')).toBeNull();
    answer('POST', '/c1/test');
    http.expectNone((request) => request.method === 'POST');
    expect(test.getAttribute('aria-disabled')).toBeNull();
  });


  const fail = (end: string): void => {
    http.expectOne((request) => request.method === 'GET' && request.url.endsWith(end)).flush(null, { status: 500, statusText: 'Server Error' });
    TestBed.tick();
    fixture.detectChanges();
    TestBed.tick();
  };
  const heading = (): HTMLElement => element().querySelector<HTMLElement>('.card-head .container-header')!;

  it('gives the focus to the heading when the list cannot be read after a check', () => {
    render(true);
    element().querySelector<HTMLElement>('.connection-test')!.focus();
    press('.connection-test');
    answer('POST', '/c1/test');

    fail('/mcp-client/connections');

    expect(element().querySelector('.connection-test')).toBeNull();
    expect(document.activeElement).toBe(heading());
  });

  it('gives the focus to the heading when the list cannot be read after a switch-off', () => {
    render(true);
    press('.connection-off');
    press('.switch-off-confirm');
    answer('POST', '/connections/c1/switch-off');
    TestBed.tick();

    fail('/mcp-client/connections');

    expect(document.activeElement).toBe(heading());
  });

  it('takes no focus when the first reading of the list fails', () => {
    TestBed.configureTestingModule({ imports: [FramedConnectionsCardComponent], providers: [...ratioTestProviders()] });
    fixture = TestBed.createComponent(FramedConnectionsCardComponent);
    document.body.append(element());
    http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();

    fail('/mcp-client/connections');

    expect(document.activeElement).toBe(document.body);
  });
});
