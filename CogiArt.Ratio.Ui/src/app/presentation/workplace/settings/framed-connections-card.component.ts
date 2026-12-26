// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The connected apps as they show inside a frame around several apps: name, the status of the last check and whether it is off, read
 * only and without any part of a token or an address. A connection is changed on Ratio's own page, so every command leads there.
 * When the list cannot be read, the card holds only the sentence that says where it is managed.
 * @param connections - The connections; null before they are read and when reading failed
 */
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { KcIconCommandDirective, safeWebAddress } from '@cogiart/common/core';
import { KC_FRAME_OUTSIDE, KcOwnPageNoteComponent, KcSettingsCardComponent } from '@cogiart/common/frame';
import { DataMcpClientService, MCP_CLIENT_ICONS, MCP_CLIENT_OTHER_STATUS_KEY, MCP_CLIENT_STATUS_KEYS, McpClientConnection, McpClientConnectionStatus } from '@cogiart/common/mcp-client';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { catchError, of } from 'rxjs';

@Component({
  selector: 'ratio-framed-connections-card',
  imports: [FaIconComponent, KcIconCommandDirective, KcOwnPageNoteComponent, KcSettingsCardComponent, TranslateModule],
  templateUrl: './framed-connections-card.component.html',
  styleUrl: './framed-connections-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FramedConnectionsCardComponent {
  protected readonly icons = MCP_CLIENT_ICONS;
  protected readonly connections = toSignal<readonly McpClientConnection[] | null>(
    inject(DataMcpClientService)
      .connections()
      .pipe(catchError(() => of(null))),
    { initialValue: null },
  );
  private readonly window = inject(DOCUMENT).defaultView;
  private readonly origin = safeWebAddress(inject(KC_FRAME_OUTSIDE, { optional: true })?.ownAddress ?? null);
  /** Without a known address of the app there is nowhere to lead, so no command is shown. */
  protected readonly leads = this.origin !== null;

  protected statusKey(status: McpClientConnectionStatus): string {
    return MCP_CLIENT_STATUS_KEYS[status] ?? MCP_CLIENT_OTHER_STATUS_KEY;
  }

  protected openOwnPage(): void {
    if (this.origin !== null) this.window?.open(this.origin + '/settings', '_blank', 'noopener,noreferrer');
  }
}
