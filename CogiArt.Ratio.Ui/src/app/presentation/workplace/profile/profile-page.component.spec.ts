// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { ProfilePageComponent } from './profile-page.component';

describe('ProfilePageComponent', () => {
  it('shows theme and language in the section for all apps and the own section after it', () => {
    TestBed.configureTestingModule({ imports: [ProfilePageComponent], providers: [...ratioTestProviders(), provideRouter([])] });
    const fixture = TestBed.createComponent(ProfilePageComponent);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('#kc-section-all kc-appearance-card')).not.toBeNull();
    expect(element.querySelector('#kc-section-conduct kc-section-header h2')).not.toBeNull();
  });
});
