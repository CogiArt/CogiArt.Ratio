// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Carries a request to open the settings at a section from places that are not the shell (the speech hint of the library's bar) to the
 * shell, which shows the settings page and then clears the request.
 * @param requested - The settings section somebody asked for, or null when nothing waits
 */
import { Injectable, signal } from '@angular/core';
import { SettingsSection } from '../../domain/constants/settings-sections.constants';

@Injectable({ providedIn: 'root' })
export class SettingsRequestService {
  private readonly section = signal<SettingsSection | null>(null);

  readonly requested = this.section.asReadonly();

  open(section: SettingsSection): void {
    this.section.set(section);
  }

  clear(): void {
    this.section.set(null);
  }
}
