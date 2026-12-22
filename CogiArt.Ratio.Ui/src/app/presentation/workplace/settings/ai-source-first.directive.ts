// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Placed on the tile of the card "Settings from another app" inside the AI section (kc-llm-settings-section): while no provider is
 * entered in Ratio (no stored key, nothing shared, no enabled provider that needs no key) the tile stands first (class is-first)
 * and the page recommends it. Not while the providers are locked by configuration. While the lists reload the last answer stays, so
 * the tile does not jump.
 * @param recommended - True while the tile stands first and is recommended
 */
import { computed, Directive, inject, linkedSignal } from '@angular/core';
import { LlmProvider, LlmSettingsPageService } from '@cogiart/common/llm';

@Directive({
  selector: '[ratioAiSourceFirst]',
  exportAs: 'ratioAiSourceFirst',
  host: { '[class.is-first]': 'recommended()' },
})
export class AiSourceFirstDirective {
  private readonly page = inject(LlmSettingsPageService);

  private readonly noneEntered = linkedSignal<{ loading: boolean; none: boolean }, boolean>({
    source: () => ({ loading: this.page.loading(), none: this.page.loadErrorKey() === null && !this.page.providers().some(isEntered) }),
    computation: ({ loading, none }, previous) => (loading ? (previous?.value ?? false) : none),
  });

  readonly recommended = computed(() => this.noneEntered() && !this.page.providerSettingsLocked());
}

function isEntered(provider: LlmProvider): boolean {
  return provider.isShared || provider.hasApiKey || (provider.isEnabled && !provider.requiresApiKey);
}
