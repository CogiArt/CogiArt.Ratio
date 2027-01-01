// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The connected apps as they show inside a frame around several apps: name, the status of the last check and whether it is off, without
 * any part of a token or an address. Here a connection is checked, its tools are shown and read again, and it or one tool is switched
 * off. Everything else (switching on, adding, name, address, token, delete) is done on Ratio's own page. A switched off connection is
 * not checked from here. While a write is on its way the commands only say that they are unavailable, so the pressed one keeps
 * the focus and Escape still reaches the card; a held Enter presses nothing. Switching off asks first, in the card itself, because switching on again is not possible here; the
 * question goes when what it asks about turns out to be off already. Opening or closing tools keeps the pressed command where it
 * was, also when a list above it closes. After a check the focus returns to its command, or to the
 * tools command of the connection when that one is gone. When the list cannot be read, the card holds only the sentence that says where it is managed, and a focus that was in the card
 * goes to its heading.
 * @param connections - The connections; null before they are read and when reading failed
 * @param openId - The connection whose tools are shown, or null
 * @param tools - The tools of that connection; null while they are read
 * @param asking - The connection or tool the card asks about before it switches it off, or null
 * @param written - Says that a check, a reading of tools or a switch-off was answered, well or not
 * @param busy - A write is on its way, so no second one starts
 * @param failed - The last write was refused or did not arrive
 */
import { DOCUMENT, NgTemplateOutlet } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, inject, Injector, OnInit, afterNextRender, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { KC_API_BASE, KcIconCommandDirective, KcRefuseHeldKeyDirective, safeWebAddress } from '@cogiart/common/core';
import { KC_FRAME_OUTSIDE, KcOwnPageNoteComponent, KcSettingsCardComponent } from '@cogiart/common/frame';
import { DataMcpClientService, MCP_CLIENT_ICONS, MCP_CLIENT_OTHER_STATUS_KEY, MCP_CLIENT_POLICY_KEYS, MCP_CLIENT_STATUS_KEYS, McpClientConnection, McpClientConnectionStatus, McpClientTool } from '@cogiart/common/mcp-client';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { catchError, Observable, of } from 'rxjs';
import { connectionOffRoute, toolOffRoute } from '../../../domain/constants/connection-switch.constants';
import { KeptPlace } from './kept-place.interface';
import { SwitchOffQuestion } from './switch-off-question.interface';
import { SETTINGS_CONNECTION_PARAMETER } from '../../../domain/constants/waiting-tools.constants';
import { SETTINGS_SECTION_MCP_CLIENT } from '../../../domain/constants/settings-sections.constants';
import { waitingSentences } from '../../../domain/helpers/waiting-sentences.helper';
import { WaitingSentence } from '../../../domain/models/runs/waiting-sentence.interface';

const CARD_HEADING = '.card-head .container-header';
const SCROLLING_OVERFLOWS: readonly string[] = ['auto', 'scroll'];

@Component({
  selector: 'ratio-framed-connections-card',
  imports: [FaIconComponent, KcIconCommandDirective, KcOwnPageNoteComponent, KcSettingsCardComponent, NgTemplateOutlet, TranslateModule],
  templateUrl: './framed-connections-card.component.html',
  styleUrl: './framed-connections-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(keydown.escape)': 'asking() && keepOn($event)' },
  hostDirectives: [KcRefuseHeldKeyDirective],
})
export class FramedConnectionsCardComponent implements OnInit {
  readonly written = output();
  protected readonly icons = MCP_CLIENT_ICONS;
  protected readonly policyKeys = MCP_CLIENT_POLICY_KEYS;
  protected readonly connections = signal<readonly McpClientConnection[] | null>(null);
  protected readonly openId = signal<string | null>(null);
  protected readonly tools = signal<readonly McpClientTool[] | null>(null);
  protected readonly asking = signal<SwitchOffQuestion | null>(null);
  protected readonly waiting = signal<Readonly<Record<string, readonly WaitingSentence[]>>>({});
  protected readonly connectionOffRoute = connectionOffRoute;
  protected readonly toolOffRoute = toolOffRoute;
  protected readonly busy = signal(false);
  protected readonly failed = signal(false);
  private place: KeptPlace | null = null;
  private readonly data = inject(DataMcpClientService);
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);
  private readonly destroyed = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly document = inject(DOCUMENT);
  private readonly window = this.document.defaultView;
  private readonly origin = safeWebAddress(inject(KC_FRAME_OUTSIDE, { optional: true })?.ownAddress ?? null);
  /** Without a known address of the app there is nowhere to lead, so no command is shown. */
  protected readonly leads = this.origin !== null;

  ngOnInit(): void {
    this.readConnections();
  }

  protected toggleTools(connectionId: string, event: Event): void {
    this.keepPlace(event.currentTarget as HTMLElement);
    const open = this.openId() === connectionId ? null : connectionId;
    this.openId.set(open);
    this.asking.set(null);
    this.tools.set(null);
    if (open !== null) this.readTools(open);
  }

  protected test(connectionId: string, event: Event): void {
    this.write(this.data.test(connectionId), event.currentTarget as HTMLElement);
  }

  protected refresh(connectionId: string, event: Event): void {
    this.write(this.data.refreshTools(connectionId), event.currentTarget as HTMLElement);
  }

  protected ask(id: string, name: string, route: string, event: Event): void {
    if (this.busy()) return;
    this.asking.set({ id, name, route, command: event.currentTarget as HTMLElement });
    this.focusNext(() => this.host.querySelector('.switch-off-cancel'));
  }

  protected keepOn(event?: Event): void {
    event?.stopPropagation();
    const asked = this.asking();
    this.asking.set(null);
    if (asked !== null) this.focusNext(() => asked.command);
  }

  /** The command that asked goes away with the answer, so the focus moves to the tools command of the same connection. */
  protected switchOff(): void {
    const asked = this.asking();
    if (asked === null || this.busy()) return;
    const tools = this.host.querySelector('.switch-off-question')?.closest('[data-connection]')?.querySelector<HTMLElement>('.connection-tools');
    this.asking.set(null);
    this.focusNext(() => tools ?? null);
    this.write(this.http.post(this.apiBase + asked.route, null));
  }

  /** A list that closes above the pressed command moves it, so the page scrolls by as much once the rows are drawn. */
  private keepPlace(command: HTMLElement): void {
    const top = command.getBoundingClientRect().top;
    this.place = { command, area: this.scrollingArea(command), top, scrolledTo: null };
    this.restorePlace();
  }

  /** Once more when the new list is there; a page the owner has scrolled since stays where it is. */
  private restorePlace(): void {
    const place = this.place;
    if (place === null) return;
    afterNextRender(
      () => {
        if (!place.command.isConnected) return;
        const area = place.area;
        if (place.scrolledTo !== null && area.scrollTop !== place.scrolledTo) return;
        area.scrollTop += place.command.getBoundingClientRect().top - place.top;
        place.scrolledTo = area.scrollTop;
      },
      { injector: this.injector },
    );
  }

  private scrollingArea(command: HTMLElement): Element {
    for (let element = command.parentElement; element !== null; element = element.parentElement) {
      const overflows = element.scrollHeight > element.clientHeight;
      if (overflows && SCROLLING_OVERFLOWS.includes(this.window?.getComputedStyle(element).overflowY ?? '')) return element;
    }
    return this.document.documentElement;
  }

  /** The heading of the card stays when its rows are gone. */
  private heading(): HTMLElement | null {
    const heading = this.host.querySelector<HTMLElement>(CARD_HEADING);
    if (heading !== null) heading.tabIndex = -1;
    return heading;
  }

  private focusNext(find: () => HTMLElement | null): void {
    afterNextRender(() => find()?.focus(), { injector: this.injector });
  }

  /** A command that is gone lost the focus to the page; the tools command of its connection stands in for a gone one. */
  private holdFocus(command: HTMLElement): void {
    const row = command.closest('[data-connection]');
    this.focusNext(() => (this.document.activeElement !== this.document.body ? null : command.isConnected ? command : (row?.querySelector<HTMLElement>('.connection-tools') ?? null)));
  }

  private dropQuestion(isOff: (id: string) => boolean): void {
    const asked = this.asking();
    if (asked === null || !isOff(asked.id)) return;
    this.asking.set(null);
    this.holdFocus(asked.command);
  }

  private write(request: Observable<unknown>, command?: HTMLElement): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.failed.set(false);
    request.pipe(takeUntilDestroyed(this.destroyed)).subscribe({
      next: () => this.afterWrite(command),
      error: () => {
        this.failed.set(true);
        this.afterWrite(command);
      },
    });
  }

  private afterWrite(command?: HTMLElement): void {
    this.busy.set(false);
    this.written.emit();
    if (command) this.holdFocus(command);
    this.readConnections(command);
    const open = this.openId();
    if (open !== null) this.readTools(open, command);
  }

  private readConnections(command?: HTMLElement): void {
    this.data
      .connections()
      .pipe(
        catchError(() => of(null)),
        takeUntilDestroyed(this.destroyed),
      )
      .subscribe((list) => {
        const held = list === null && this.host.contains(this.document.activeElement);
        if (list === null) this.asking.set(null);
        this.dropQuestion((id) => list?.some((connection) => connection.id === id && !connection.enabled) ?? false);
        this.connections.set(list);
        this.readWaiting(list ?? []);
        if (command) this.holdFocus(command);
        if (held) this.focusNext(() => (this.document.activeElement === this.document.body ? this.heading() : null));
      });
  }

  /** For each connection with tools the owner has not accepted: one sentence each about what waits. */
  private readWaiting(connections: readonly McpClientConnection[]): void {
    this.waiting.set({});
    for (const connection of connections.filter((one) => one.enabled && one.toolCounts.new + one.toolCounts.changed > 0)) {
      this.data
        .tools(connection.id)
        .pipe(
          catchError(() => of(null)),
          takeUntilDestroyed(this.destroyed),
        )
        .subscribe((list) => {
          const waiting = (list ?? []).filter((tool) => tool.state === 'New' || (tool.state === 'Changed' && tool.policy !== 'Off'));
          if (waiting.length === 0) return;
          const tools = waiting.map((tool) => ({ name: tool.name, title: tool.title || tool.name }));
          this.waiting.update((known) => ({ ...known, [connection.id]: waitingSentences(connection.name, tools) }));
        });
    }
  }

  private readTools(connectionId: string, command?: HTMLElement): void {
    this.data
      .tools(connectionId)
      .pipe(
        catchError(() => of(null)),
        takeUntilDestroyed(this.destroyed),
      )
      .subscribe((list) => {
        if (this.openId() !== connectionId) return;
        this.dropQuestion((id) => list?.some((tool) => tool.id === id && tool.policy === 'Off') ?? false);
        this.tools.set(list);
        this.restorePlace();
        this.place = null;
        if (command) this.holdFocus(command);
      });
  }

  protected statusKey(status: McpClientConnectionStatus): string {
    return MCP_CLIENT_STATUS_KEYS[status] ?? MCP_CLIENT_OTHER_STATUS_KEY;
  }

  /** With a connection: the own page opens at the connected apps with that connection's tools open. */
  protected openOwnPage(connectionId?: string): void {
    const place = connectionId ? `?section=${SETTINGS_SECTION_MCP_CLIENT}&${SETTINGS_CONNECTION_PARAMETER}=${encodeURIComponent(connectionId)}` : '';
    if (this.origin !== null) this.window?.open(this.origin + '/settings' + place, '_blank', 'noopener,noreferrer');
  }
}
