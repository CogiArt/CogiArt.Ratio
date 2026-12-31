// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The preferences in the profile: the owner's own sentence and, marked as such, the version for the model. */
import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { memoryItem, memoryOverview } from '../../../../testing/memory-fixtures.testing';
import { ratioTestProviders } from '../../../../testing/ratio-test-providers.testing';
import { PreferencesCardComponent } from './preferences-card.component';

describe('PreferencesCardComponent', () => {
  it('shows the sentence of the owner and marks the stored text as the version for the model', () => {
    TestBed.configureTestingModule({ imports: [PreferencesCardComponent, TranslateModule.forRoot()], providers: [ratioTestProviders(), provideRouter([])] });
    const fixture = TestBed.createComponent(PreferencesCardComponent);
    fixture.detectChanges();
    const item = memoryItem({ kind: 'Preference', text: 'Keep answers short.', originQuote: 'Antworte immer kurz.' });
    TestBed.inject(HttpTestingController).expectOne('/api/memory').flush(memoryOverview([item]));
    fixture.detectChanges();

    const row = (fixture.nativeElement as HTMLElement).querySelector('.ratio-preferences-list li');
    const lines = Array.from(row?.children ?? []).map((line) => line.textContent?.replace(/\s+/g, ' ').trim());
    expect(lines).toEqual(['ratio.memory.original Antworte immer kurz.', 'ratio.memory.version Keep answers short.']);
  });
});
