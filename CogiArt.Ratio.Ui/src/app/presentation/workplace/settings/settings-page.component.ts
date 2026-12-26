// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Settings page of Ratio in the outline all apps share (kc-app-sections): theme, language and the sign-in to Ratio are in the profile, everything below is
 * Ratio's own section, the connected apps and what they may do first: in the section "AI" the library's LLM section (providers, models, model per task with the tasks
 * orchestration and summary, sync log, and the card "Settings from another app", which links the app that keeps the AI
 * providers; while no provider is entered it stands first and is recommended, AiSourceFirstDirective), in the section "Other apps" the connections and audit cards of the McpClient area (the apps on
 * this PC whose tools Ratio may use), and in the section "Speech" the recognition choice, the microphone test, the voice (spoken replies on or off, voice, speech interruption) and the name list of the Speech area (the hint that the speech
 * service does not answer opens this section).
 * @param section - The section to bring into view when the page opens (a notice on the main page leads there, by the query parameter section of the route; an unknown name counts as none), or null
 */
import { afterRenderEffect, ChangeDetectionStrategy, Component, ElementRef, inject, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { KcAppLinkSourceCardComponent } from '@cogiart/common/app-link';
import { KC_FRAME_OUTSIDE, KcAppSectionsComponent, KcOwnPageNoteComponent, KcPageTitleComponent, KcSectionHeaderComponent, KcSettingsCardComponent } from '@cogiart/common/frame';
import { KcBarRole } from '@cogiart/common/bar';
import { KcLlmSettingsSectionComponent } from '@cogiart/common/llm';
import { KcMcpClientAuditCardComponent, KcMcpClientConnectionsCardComponent } from '@cogiart/common/mcp-client';
import { KcSpeechOutageComponent, SpeechGlossaryCardComponent, SpeechMicrophoneTestCardComponent, SpeechSettingsCardComponent, SpeechVoiceCardComponent } from '@cogiart/common/speech';
import { SETTINGS_SECTION_HEADING_IDS, SettingsSection } from '../../../domain/constants/settings-sections.constants';
import { toSettingsSection } from '../../../domain/helpers/settings-section.helper';
import { scrollToSection } from '../../shared/fragment-scroll/scroll-to-section';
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
    KcSpeechOutageComponent,
    SpeechSettingsCardComponent,
    SpeechMicrophoneTestCardComponent,
    SpeechVoiceCardComponent,
    SpeechGlossaryCardComponent,
    KcOwnPageNoteComponent,
    KcSettingsCardComponent,
  ],
  templateUrl: './settings-page.component.html',
  styleUrl: './settings-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsPageComponent {
  /** Inside a frame around several apps the house's shared page carries the recognition settings and the name list, once. */
  protected readonly framed = inject(KC_FRAME_OUTSIDE, { optional: true }) !== null;
  readonly section = input<SettingsSection | null, string | null | undefined>(null, { transform: toSettingsSection });
  protected readonly role = KcBarRole.CONDUCT;
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly scrollAgain = scrollToSection(Object.values(SETTINGS_SECTION_HEADING_IDS));

  constructor() {
    afterRenderEffect(() => this.reveal());
  }

  /** Brings the named section into view: when the page opens, when another one is named, and again once the AI cards have their height. */
  protected loaded(): void {
    this.scrollAgain();
    this.reveal();
  }

  private reveal(): void {
    const section = this.section();
    if (section !== null) {
      this.host.nativeElement.querySelector(`#${SETTINGS_SECTION_HEADING_IDS[section]}`)?.scrollIntoView?.();
    }
  }
}
