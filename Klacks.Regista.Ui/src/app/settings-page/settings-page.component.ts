// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Settings page of Regista, laid out like the settings pages of the sister apps: in the section "Appearance" the library's appearance
 * card (colour scheme and UI language), in the section "AI" the library's LLM section (providers, models, model per task with the tasks
 * orchestration and summary, sync log), in the section "Other apps" the connections and audit cards of the McpClient area (the apps on
 * this PC whose tools Regista may use), in the section "Speech" the recognition choice and the microphone test of the Speech area (the hint that the speech
 * service does not answer opens this section), and in the section "Security" the authenticator card and the sign-in log of the Auth area.
 * @param section - The section to bring into view when the page opens (a notice on the main page leads there), or null
 */
import { afterNextRender, ChangeDetectionStrategy, Component, ElementRef, inject, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { AppearanceCardComponent } from '@klacks/common/appearance/card';
import { KcSignInLogCardComponent, KcTotpCardComponent } from '@klacks/common/auth';
import { KcLlmSettingsSectionComponent } from '@klacks/common/llm';
import { KcMcpClientAuditCardComponent, KcMcpClientConnectionsCardComponent } from '@klacks/common/mcp-client';
import { SpeechMicrophoneTestCardComponent, SpeechSettingsCardComponent } from '@klacks/common/speech';
import { SETTINGS_SECTION_HEADING_IDS, SettingsSection } from '../regista.constants';

@Component({
  selector: 'regista-settings-page',
  imports: [
    TranslateModule,
    AppearanceCardComponent,
    KcLlmSettingsSectionComponent,
    KcMcpClientConnectionsCardComponent,
    KcMcpClientAuditCardComponent,
    KcTotpCardComponent,
    KcSignInLogCardComponent,
    SpeechSettingsCardComponent,
    SpeechMicrophoneTestCardComponent,
  ],
  templateUrl: './settings-page.component.html',
  styleUrl: './settings-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsPageComponent {
  readonly section = input<SettingsSection | null>(null);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  constructor() {
    afterNextRender(() => {
      const section = this.section();
      if (section !== null) {
        this.host.nativeElement.querySelector(`#${SETTINGS_SECTION_HEADING_IDS[section]}`)?.scrollIntoView?.();
      }
    });
  }
}
