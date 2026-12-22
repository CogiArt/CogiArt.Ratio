// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Settings page of Ratio, laid out like the settings pages of the sister apps: in the section "Appearance" the library's appearance
 * card (colour scheme and UI language), in the section "AI" the library's LLM section (providers, models, model per task with the tasks
 * orchestration and summary, sync log), in the section "Other apps" the connections and audit cards of the McpClient area (the apps on
 * this PC whose tools Ratio may use), in the section "Speech" the recognition choice and the microphone test of the Speech area (the hint that the speech
 * service does not answer opens this section), and in the section "Security" the authenticator card and the sign-in log of the Auth area.
 * Inside the client shell, which hides header and navigation, the page links to the memory page.
 * @param section - The section to bring into view when the page opens (a notice on the main page leads there, by the query parameter section of the route; an unknown name counts as none), or null
 */
import { afterNextRender, ChangeDetectionStrategy, Component, ElementRef, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { AppearanceCardComponent } from '@cogiart/common/appearance/card';
import { KcSignInLogCardComponent, KcTotpCardComponent } from '@cogiart/common/auth';
import { KcShellHostService } from '@cogiart/common/core';
import { KcLlmSettingsSectionComponent } from '@cogiart/common/llm';
import { KcMcpClientAuditCardComponent, KcMcpClientConnectionsCardComponent } from '@cogiart/common/mcp-client';
import { SpeechMicrophoneTestCardComponent, SpeechSettingsCardComponent } from '@cogiart/common/speech';
import { MEMORY_URL } from '../../../domain/constants/app-paths.constants';
import { SETTINGS_SECTION_HEADING_IDS, SettingsSection } from '../../../domain/constants/settings-sections.constants';
import { toSettingsSection } from '../../../domain/helpers/settings-section.helper';

@Component({
  selector: 'ratio-settings-page',
  imports: [
    TranslateModule,
    RouterLink,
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
  readonly hosted = inject(KcShellHostService).isHosted;
  readonly memoryUrl = MEMORY_URL;
  readonly section = input<SettingsSection | null, string | null | undefined>(null, { transform: toSettingsSection });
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
