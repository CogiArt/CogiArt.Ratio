// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The connected apps as they show inside a frame around several apps: name, the status of the last check and whether it is off, without
 * any part of a token or an address. Here a connection is checked, its tools are shown and read again, and it or one tool is switched
 * off. Everything else (switching on, adding, name, address, token, delete) is done on Ratio's own page. A switched off connection is
 * not checked from here. When the list cannot be read, the card holds only the sentence that says where it is managed.
 * @param connections - The connections; null before they are read and when reading failed
 * @param openId - The connection whose tools are shown, or null
 * @param tools - The tools of that connection; null while they are read
 * @param busy - A write is on its way, so no second one starts
 * @param failed - The last write was refused or did not arrive
 */
import { DOCUMENT } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { KC_API_BASE, KcIconCommandDirective, safeWebAddress } from '@cogiart/common/core';
import { KC_FRAME_OUTSIDE, KcOwnPageNoteComponent, KcSettingsCardComponent } from '@cogiart/common/frame';
import { DataMcpClientService, MCP_CLIENT_ICONS, MCP_CLIENT_OTHER_STATUS_KEY, MCP_CLIENT_POLICY_KEYS, MCP_CLIENT_STATUS_KEYS, McpClientConnection, McpClientConnectionStatus, McpClientTool } from '@cogiart/common/mcp-client';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { catchError, Observable, of } from 'rxjs';
import { connectionOffRoute, toolOffRoute } from '../../../domain/constants/connection-switch.constants';

@Component({
  selector: 'ratio-framed-connections-card',
  imports: [FaIconComponent, KcIconCommandDirective, KcOwnPageNoteComponent, KcSettingsCardComponent, TranslateModule],
  templateUrl: './framed-connections-card.component.html',
  styleUrl: './framed-connections-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FramedConnectionsCardComponent implements OnInit {
  protected readonly icons = MCP_CLIENT_ICONS;
  protected readonly policyKeys = MCP_CLIENT_POLICY_KEYS;
  protected readonly connections = signal<readonly McpClientConnection[] | null>(null);
  protected readonly openId = signal<string | null>(null);
  protected readonly tools = signal<readonly McpClientTool[] | null>(null);
  protected readonly busy = signal(false);
  protected readonly failed = signal(false);
  private readonly data = inject(DataMcpClientService);
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);
  private readonly destroyed = inject(DestroyRef);
  private readonly window = inject(DOCUMENT).defaultView;
  private readonly origin = safeWebAddress(inject(KC_FRAME_OUTSIDE, { optional: true })?.ownAddress ?? null);
  /** Without a known address of the app there is nowhere to lead, so no command is shown. */
  protected readonly leads = this.origin !== null;

  ngOnInit(): void {
    this.readConnections();
  }

  protected toggleTools(connectionId: string): void {
    const open = this.openId() === connectionId ? null : connectionId;
    this.openId.set(open);
    this.tools.set(null);
    if (open !== null) this.readTools(open);
  }

  protected test(connectionId: string): void {
    this.write(this.data.test(connectionId));
  }

  protected refresh(connectionId: string): void {
    this.write(this.data.refreshTools(connectionId));
  }

  protected switchOff(connectionId: string): void {
    this.write(this.http.post(this.apiBase + connectionOffRoute(connectionId), null));
  }

  protected switchToolOff(toolId: string): void {
    this.write(this.http.post(this.apiBase + toolOffRoute(toolId), null));
  }

  private write(request: Observable<unknown>): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.failed.set(false);
    request.pipe(takeUntilDestroyed(this.destroyed)).subscribe({
      next: () => this.afterWrite(),
      error: () => {
        this.failed.set(true);
        this.afterWrite();
      },
    });
  }

  private afterWrite(): void {
    this.busy.set(false);
    this.readConnections();
    const open = this.openId();
    if (open !== null) this.readTools(open);
  }

  private readConnections(): void {
    this.data
      .connections()
      .pipe(
        catchError(() => of(null)),
        takeUntilDestroyed(this.destroyed),
      )
      .subscribe((list) => this.connections.set(list));
  }

  private readTools(connectionId: string): void {
    this.data
      .tools(connectionId)
      .pipe(
        catchError(() => of(null)),
        takeUntilDestroyed(this.destroyed),
      )
      .subscribe((list) => {
        if (this.openId() === connectionId) this.tools.set(list);
      });
  }

  protected statusKey(status: McpClientConnectionStatus): string {
    return MCP_CLIENT_STATUS_KEYS[status] ?? MCP_CLIENT_OTHER_STATUS_KEY;
  }

  protected openOwnPage(): void {
    if (this.origin !== null) this.window?.open(this.origin + '/settings', '_blank', 'noopener,noreferrer');
  }
}
