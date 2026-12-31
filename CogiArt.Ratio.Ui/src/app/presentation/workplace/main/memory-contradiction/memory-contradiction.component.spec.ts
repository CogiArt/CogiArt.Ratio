// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The hint on a possible contradiction: its button names the earlier entry as the version for the model. */
import { TestBed } from '@angular/core/testing';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { ratioTestProviders } from '../../../../testing/ratio-test-providers.testing';
import { MemoryContradictionComponent } from './memory-contradiction.component';

describe('MemoryContradictionComponent', () => {
  it('says that the earlier entry its button names is the version for the model', () => {
    TestBed.configureTestingModule({ imports: [MemoryContradictionComponent, TranslateModule.forRoot()], providers: ratioTestProviders() });
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', {
      'ratio.memory.action-for': '{{action}}: {{text}}',
      'ratio.memory.contradiction-withdraw': 'Take back',
      'ratio.memory.version': 'Version for the model:',
    });
    translate.use('en');
    const fixture = TestBed.createComponent(MemoryContradictionComponent);
    fixture.componentRef.setInput('hint', { storedItemId: 'new', oldItemId: 'old', oldText: 'Keep answers short.', oldQuote: 'Antworte kurz.' });
    fixture.detectChanges();

    const button = (fixture.nativeElement as HTMLElement).querySelector('.ratio-memory-contradiction-withdraw');
    expect(button?.getAttribute('aria-label')).toBe('Take back: Version for the model: Keep answers short.');
  });
});
