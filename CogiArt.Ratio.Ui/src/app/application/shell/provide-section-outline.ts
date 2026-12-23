// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells the library's section outline and leave guard (KC_SECTIONS_CONFIG) when Ratio holds input of its own that must not be thrown
 * away. The library's cards report their typed and once-shown values themselves; only the rest is read from the page
 * (section-outline.constants). In doubt the page stays. The main page stays mounted and needs no mention.
 */
import { DOCUMENT } from '@angular/common';
import { inject, Provider } from '@angular/core';
import { KC_SECTIONS_CONFIG, KcSectionsConfig } from '@cogiart/common/frame';
import { UNSAVED_MARKER_SELECTOR } from '../../domain/constants/section-outline.constants';

export function provideSectionOutline(): Provider {
  return {
    provide: KC_SECTIONS_CONFIG,
    useFactory: (): KcSectionsConfig => {
      const document = inject(DOCUMENT);
      return { hasUnsavedInput: () => document.querySelector(UNSAVED_MARKER_SELECTOR) !== null };
    },
  };
}
