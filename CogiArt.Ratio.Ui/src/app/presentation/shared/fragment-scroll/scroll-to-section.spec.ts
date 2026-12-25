// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { scrollToSection } from './scroll-to-section';

@Component({ selector: 'ratio-probe', template: '<section id="second"></section>' })
class ProbeComponent {
  constructor() {
    scrollToSection(['second']);
  }
}

describe('scrolling to a named section', () => {
  const fragment = new BehaviorSubject<string | null>(null);
  const scroll = vi.fn();

  beforeEach(() => {
    scroll.mockClear();
    HTMLElement.prototype.scrollIntoView = scroll;
    TestBed.configureTestingModule({ providers: [{ provide: ActivatedRoute, useValue: { fragment } }] });
  });

  it('scrolls to the section of the address, also when it changes on the same page', async () => {
    const fixture = TestBed.createComponent(ProbeComponent);
    await fixture.whenStable();
    expect(scroll).not.toHaveBeenCalled();

    fragment.next('second');
    TestBed.tick();
    await fixture.whenStable();

    expect(scroll).toHaveBeenCalledTimes(1);
  });
});
