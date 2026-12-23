// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Settings page of Ratio in the outline all apps share (kc-app-sections): theme and language are in the profile, everything below is
 * Ratio's own section: in the section "AI" the library's LLM section (providers, models, model per task with the tasks
 * orchestration and summary, sync log, and the card "Settings from another app", which links the app that keeps the AI
 * providers; while no provider is entered it stands first and is recommended, AiSourceFirstDirective), in the section "Other apps" the connections and audit cards of the McpClient area (the apps on
 * this PC whose tools Ratio may use), in the section "Speech" the recognition choice and the microphone test of the Speech area (the hint that the speech
 * service does not answer opens this section), and in the section "Security" the authenticator card and the sign-in log of the Auth area.
 * @param section - The section to bring into view when the page opens (a notice on the main page leads there, by the query parameter section of the route; an unknown name counts as none), or null
 */
import { afterNextRender, ChangeDetectionStrategy, Component, ElementRef, inject, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { KcAppLinkSourceCardComponent } from '@cogiart/common/app-link';
import { KcAppSectionsComponent, KcPageTitleComponent, KcSectionHeaderComponent } from '@cogiart/common/frame';
import { KcBarRole } from '@cogiart/common/bar';
import { KcSignInLogCardComponent, KcTotpCardComponent } from '@cogiart/common/auth';
import { KcLlmSettingsSectionComponent } from '@cogiart/common/llm';
import { KcMcpClientAuditCardComponent, KcMcpClientConnectionsCardComponent } from '@cogiart/common/mcp-client';
import { SpeechMicrophoneTestCardComponent, SpeechSettingsCardComponent } from '@cogiart/common/speech';
import { SETTINGS_SECTION_HEADING_IDS, SettingsSection } from '../../../domain/constants/settings-sections.constants';
import { toSettingsSection } from '../../../domain/helpers/settings-section.helper';
import { AiSourceFirstDirective } from './ai-source-first.directive';

@Component({
  selector: 'ratio-settings-page',
  imports: [
    TranslateModule,
    KcPageTitleComponent,
    KcSectionHeaderComponent,
    KcAppSectionsComponent,
    KcLlmSettingsSectionComponent,
    KcAppLinkSourceCardComponent,
    AiSourceFirstDirective,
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
  readonly section = input<SettingsSection | null, string | null | undefined>(null, { transform: toSettingsSection });
  protected readonly role = KcBarRole.CONDUCT;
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
