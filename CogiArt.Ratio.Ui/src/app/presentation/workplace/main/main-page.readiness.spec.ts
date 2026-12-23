// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { MainPageComponent } from './main-page.component';

describe('MainPageComponent readiness', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [MainPageComponent], providers: ratioTestProviders() });
  });

  function render() {
    const fixture = TestBed.createComponent(MainPageComponent);
    fixture.detectChanges();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  const texts = (element: HTMLElement): string[] =>
    Array.from(element.querySelectorAll('.ratio-notice-text'), (node) => (node.textContent ?? '').trim());

  it('says what is missing before the first request, with the way to fix it', () => {
    const { fixture, element } = render();

    fixture.componentRef.setInput('readiness', [
      { kind: 'NotConnected', app: 'Dictor' },
      { kind: 'NoModel', app: '' },
    ]);
    fixture.detectChanges();

    expect(texts(element)).toEqual(['ratio.notice.not-connected', 'ratio.notice.no-model']);
    expect(element.querySelectorAll('.ratio-notice-link')).toHaveLength(2);
  });

  it('shows nothing while the readiness is not known and no run exists', () => {
    const { element } = render();

    expect(element.querySelector('#ratio-notices')).toBeNull();
  });

  it('is headed by the name of the page, not of the app', () => {
    const { element } = render();

    expect(element.querySelector('#ratio-main-headline')?.textContent?.trim()).toBe('ratio.chat.title');
  });
});
