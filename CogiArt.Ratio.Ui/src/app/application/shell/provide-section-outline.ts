// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells the library's shared settings outline (KC_SECTIONS_CONFIG) when Ratio holds input that a jump from the client shell must not
 * throw away: an open editor on the memory page. The main page stays mounted, so its draft needs no mention.
 */
import { DOCUMENT } from '@angular/common';
import { inject, Provider } from '@angular/core';
import { KC_SECTIONS_CONFIG, KcSectionsConfig } from '@cogiart/common/frame';
import { UNSAVED_EDITOR_SELECTOR } from '../../domain/constants/section-outline.constants';

export function provideSectionOutline(): Provider {
  return {
    provide: KC_SECTIONS_CONFIG,
    useFactory: (): KcSectionsConfig => {
      const document = inject(DOCUMENT);
      return { hasUnsavedInput: () => document.querySelector(UNSAVED_EDITOR_SELECTOR) !== null };
    },
  };
}
