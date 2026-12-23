// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells the library's shared settings outline (KC_SECTIONS_CONFIG) when Ratio holds input that a jump from the client shell must not
 * throw away. The library's cards offer no such state, so the page is read: the markers and typed fields of section-outline.constants.
 * In doubt the page stays. The main page stays mounted and has no composer inside the client shell, so it needs no mention.
 */
import { DOCUMENT } from '@angular/common';
import { inject, Provider } from '@angular/core';
import { KC_SECTIONS_CONFIG, KcSectionsConfig } from '@cogiart/common/frame';
import { TYPED_FIELD_SELECTOR, UNSAVED_MARKER_SELECTOR } from '../../domain/constants/section-outline.constants';

export function provideSectionOutline(): Provider {
  return {
    provide: KC_SECTIONS_CONFIG,
    useFactory: (): KcSectionsConfig => {
      const document = inject(DOCUMENT);
      return {
        hasUnsavedInput: () =>
          document.querySelector(UNSAVED_MARKER_SELECTOR) !== null ||
          Array.from(document.querySelectorAll<HTMLInputElement>(TYPED_FIELD_SELECTOR)).some((field) => field.value !== ''),
      };
    },
  };
}
