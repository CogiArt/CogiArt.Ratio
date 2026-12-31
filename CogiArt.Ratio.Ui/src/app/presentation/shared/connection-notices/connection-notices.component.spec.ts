// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { KcSessionKindValue, KcSessionRestrictionService } from '@cogiart/common/core';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { ConnectionNoticesComponent } from './connection-notices.component';

describe('ConnectionNoticesComponent', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: ratioTestProviders() });
  });

  it('puts a warning sign before each notice where it is asked for', () => {
    const fixture = TestBed.createComponent(ConnectionNoticesComponent);
    fixture.componentRef.setInput('notices', [{ kind: 'NoModel', app: '' }]);
    fixture.detectChanges();
    const sign = (): Element | null => (fixture.nativeElement as HTMLElement).querySelector('.ratio-notice-sign');
    expect(sign()).toBeNull();

    fixture.componentRef.setInput('warningSign', true);
    fixture.detectChanges();
    expect(sign()?.getAttribute('aria-hidden')).toBe('true');
    expect((fixture.nativeElement as HTMLElement).querySelector('#ratio-notices')).toBeNull();
  });

  it.each([
    [KcSessionKindValue.OWN, 'ratio.notice.no-model'],
    [KcSessionKindValue.HOUSE, 'ratio.notice.no-model-house'],
  ])('names the settings where the missing model is chosen (%s)', (kind, text) => {
    TestBed.inject(KcSessionRestrictionService).setKind(kind);
    const fixture = TestBed.createComponent(ConnectionNoticesComponent);
    fixture.componentRef.setInput('notices', [{ kind: 'NoModel', app: '' }]);
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('.ratio-notice-text')?.textContent?.trim()).toBe(text);
  });

  it('offers the way to one place in the settings once, under the last notice it fixes', () => {
    const fixture = TestBed.createComponent(ConnectionNoticesComponent);
    fixture.componentRef.setInput('notices', [
      { kind: 'NotConnected', app: 'Dictor' },
      { kind: 'NotConnected', app: 'Auditus' },
      { kind: 'NoModel', app: '' },
    ]);
    fixture.detectChanges();

    const rows = [...(fixture.nativeElement as HTMLElement).querySelectorAll('li')];
    expect(rows.map((row) => row.querySelector('button') !== null)).toEqual([true, false, true]);
  });
});
