// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Spec helper: the request composer inside a rendered page.
 * @param fixture - The fixture of a page that shows the request composer
 */
import { ComponentFixture } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { RequestComposerComponent } from '../presentation/shared/request-composer/request-composer.component';

export function composerOf(fixture: ComponentFixture<unknown>): RequestComposerComponent {
  return fixture.debugElement.query(By.directive(RequestComposerComponent)).componentInstance as RequestComposerComponent;
}
