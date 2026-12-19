// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CANDIDATE_ID, memoryCandidate, memoryItem, memoryOverview } from '../testing/memory-fixtures.testing';
import { registaTestProviders } from '../testing/regista-test-providers.testing';
import { MemoryPageComponent } from './memory-page.component';

describe('MemoryPageComponent', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [MemoryPageComponent], providers: registaTestProviders() });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function render() {
    const fixture = TestBed.createComponent(MemoryPageComponent);
    fixture.detectChanges();
    return { fixture, element: fixture.nativeElement as HTMLElement, controller: TestBed.inject(HttpTestingController) };
  }

  it('loads the overview and shows proposals, active and withdrawn items, rejected proposals and the counts', () => {
    const { fixture, element, controller } = render();
    controller.expectOne('/api/memory').flush({
      items: [memoryItem(), memoryItem({ id: 'w', text: 'Old rule.', status: 'Withdrawn' })],
      candidates: [memoryCandidate(), memoryCandidate({ id: 'r', proposedText: 'Sign with full name.', status: 'Rejected' })],
      counts: { proposed: 4, kept: 1, rejected: 1, expired: 2 },
    });
    fixture.detectChanges();

    const text = (selector: string) => Array.from(element.querySelectorAll(`${selector} .regista-memory-text`)).map((node) => node.textContent?.trim());
    expect(text('#regista-memory-waiting')).toEqual(['Keep answers short.']);
    expect(text('#regista-memory-active')).toEqual(['Address customers formally.']);
    expect(text('#regista-memory-withdrawn')).toEqual(['Old rule.']);
    expect(text('#regista-memory-rejected')).toEqual(['Sign with full name.']);
    expect(element.querySelector('#regista-memory-counts')?.textContent).toContain('regista.memory.page.counts');
    expect(element.querySelector('#regista-memory-empty')).toBeNull();
  });

  it('shows the empty text when nothing is remembered', () => {
    const { fixture, element, controller } = render();
    controller.expectOne('/api/memory').flush(memoryOverview());
    fixture.detectChanges();

    expect(element.querySelector('#regista-memory-empty')?.textContent).toContain('regista.memory.page.empty');
  });

  it('takes the overview a card answered with', () => {
    const { fixture, element, controller } = render();
    controller.expectOne('/api/memory').flush(memoryOverview([], [memoryCandidate()]));
    fixture.detectChanges();

    (element.querySelector('#regista-memory-waiting .regista-memory-accept') as HTMLButtonElement).click();
    controller.expectOne(`/api/memory/candidates/${CANDIDATE_ID}/decision`).flush(memoryOverview([memoryItem()]));
    fixture.detectChanges();

    expect(element.querySelector('#regista-memory-waiting')).toBeNull();
    expect(element.querySelector('#regista-memory-active .regista-memory-text')?.textContent).toContain('Address customers formally.');
  });

  it('shows a failed load', () => {
    const { fixture, element, controller } = render();
    controller.expectOne('/api/memory').flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(element.querySelector('#regista-memory-error')?.textContent).toContain('regista.memory.error.failed');
  });
});
