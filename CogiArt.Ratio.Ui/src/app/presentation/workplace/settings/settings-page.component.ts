// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Settings page of Ratio in the outline all apps share (kc-app-sections): theme, language and the sign-in to Ratio are in the profile, everything below is
 * Ratio's own section, the connected apps and what they may do first: in the section "AI" the library's LLM section (providers, models, model per task with the tasks
 * orchestration and summary, sync log, and the card "Settings from another app", which links the app that keeps the AI
 * providers; while no provider is entered it stands first and is recommended, AiSourceFirstDirective), in the section "Other apps" the connections and audit cards of the McpClient area (the apps on
 * this PC whose tools Ratio may use), and in the section "Speech" the recognition choice, the microphone test, the voice (spoken replies on or off, voice, speech interruption) and the name list of the Speech area (the hint that the speech
 * service does not answer opens this section). Every section folds, and a named one opens first. Inside a frame the sections are
 * named for what they hold there and the connected apps come last, as a list that leads to Ratio's own page.
 * @param section - The section to bring into view when the page opens (a notice on the main page leads there, by the query parameter section of the route; an unknown name counts as none), or null
 */
import { NgTemplateOutlet } from '@angular/common';
import { afterRenderEffect, ChangeDetectionStrategy, Component, effect, ElementRef, inject, input, untracked, viewChild } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { KcAppLinkSourceCardComponent } from '@cogiart/common/app-link';
import { KC_FRAME_OUTSIDE, KcAppSectionsComponent, KcPageTitleComponent, KcSectionHeaderComponent } from '@cogiart/common/frame';
import { KcBarRole } from '@cogiart/common/bar';
import { KcLlmSettingsSectionComponent } from '@cogiart/common/llm';
import { KcMcpClientAuditCardComponent, KcMcpClientConnectionsCardComponent } from '@cogiart/common/mcp-client';
import { KcSpeechOutageComponent, SpeechGlossaryCardComponent, SpeechMicrophoneTestCardComponent, SpeechSettingsCardComponent, SpeechVoiceCardComponent } from '@cogiart/common/speech';
import { SETTINGS_SECTION_HEADING_IDS, SettingsSection } from '../../../domain/constants/settings-sections.constants';
import { toSettingsSection } from '../../../domain/helpers/settings-section.helper';
import { scrollToSection } from '../../shared/fragment-scroll/scroll-to-section';
import { AiSourceFirstDirective } from './ai-source-first.directive';
import { FramedConnectionsCardComponent } from './framed-connections-card.component';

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
    FramedConnectionsCardComponent,
    NgTemplateOutlet,
  ],
  templateUrl: './settings-page.component.html',
  styleUrl: './settings-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsPageComponent {
  /** Inside a frame around several apps the house's shared page carries the recognition settings and the name list, once. */
  protected readonly framed = inject(KC_FRAME_OUTSIDE, { optional: true }) !== null;
  readonly section = input<SettingsSection | null, string | null | undefined>(null, { transform: toSettingsSection });
  /** The connection whose tools open by themselves, by the query parameter connection of the route. */
  readonly connection = input<string | undefined>(undefined);
  protected readonly role = KcBarRole.CONDUCT;
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly toolsFold = viewChild<KcSectionHeaderComponent>('toolsFold');
  private readonly aiFold = viewChild<KcSectionHeaderComponent>('aiFold');
  private readonly speechFold = viewChild<KcSectionHeaderComponent>('speechFold');
  private readonly scrollAgain = scrollToSection(Object.values(SETTINGS_SECTION_HEADING_IDS));

  private readonly record = viewChild(KcMcpClientAuditCardComponent);
  private readonly ownConnections = viewChild(KcMcpClientConnectionsCardComponent);
  private listRead: unknown = null;

  constructor() {
    afterRenderEffect(() => this.reveal());
    effect(() => this.followOwnConnections());
  }

  /** Opens the named section and brings it into view: when the page opens, when another one is named, and again once the AI cards have their height. */
  protected loaded(): void {
    this.scrollAgain();
    this.reveal();
  }

  /**
   * The library card reads by itself only when it is made. Its own read keeps its rows, filter and page, so it is asked for that
   * although the card does not offer it to others; the build fails when the card no longer has it.
   */
  protected readRecordAgain(): void {
    this.record()?.['reload']();
  }

  /** On Ratio's own page the library's connections card reads its list again after each of its writes; the record follows it. */
  private followOwnConnections(): void {
    const page = this.ownConnections()?.['page'];
    if (!page?.connectionsAnswered()) return;
    const list = page.connections();
    if (this.listRead !== null && this.listRead !== list) untracked(() => this.readRecordAgain());
    this.listRead = list;
  }

  private reveal(): void {
    const section = this.section();
    if (section !== null) {
      const fold = section === 'mcp-client' ? this.toolsFold() : section === 'speech' ? this.speechFold() : this.aiFold();
      // Without reading the state of the header: opening it must not run this again when the owner closes it.
      untracked(() => fold?.unfold());
      this.host.nativeElement.querySelector(`#${SETTINGS_SECTION_HEADING_IDS[section]}`)?.scrollIntoView?.();
    }
  }
}
