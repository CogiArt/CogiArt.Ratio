// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ratioTestProviders } from '../../../../testing/ratio-test-providers.testing';
import { NewConversationQuestionService } from '../../../shared/new-conversation-question.service';
import { ActionRecordComponent } from './action-record.component';

describe('ActionRecordComponent', () => {
  let confirmed: boolean;

  beforeEach(() => {
    confirmed = true;
    TestBed.configureTestingModule({
      imports: [ActionRecordComponent],
      providers: [...ratioTestProviders(), { provide: NewConversationQuestionService, useValue: { askDeleteRecord: () => Promise.resolve(confirmed) } }],
    });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  function render(count: number) {
    const fixture = TestBed.createComponent(ActionRecordComponent);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne({ method: 'GET', url: '/api/memory/record' }).flush({ count, keptDays: 400 });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    return { fixture, http, element, button: () => element.querySelector<HTMLButtonElement>('#ratio-action-record-delete') };
  }

  it('says what the record holds and how many entries it has', () => {
    const { element, button } = render(3);

    expect(element.textContent).toContain('ratio.memory.record.privacy');
    expect(element.querySelector('#ratio-action-record-count')?.textContent).toContain('ratio.memory.record.count');
    expect(button()).not.toBeNull();
  });

  it('offers nothing to delete while the record is empty', () => {
    expect(render(0).button()).toBeNull();
  });

  it('deletes the record after the question', async () => {
    const { fixture, http, button } = render(3);

    button()?.click();
    await Promise.resolve();
    http.expectOne({ method: 'DELETE', url: '/api/memory/record' }).flush({ count: 0, keptDays: 400 });
    fixture.detectChanges();

    expect(button()).toBeNull();
  });

  it('deletes nothing when the question is answered with no', async () => {
    confirmed = false;
    const { http, button } = render(3);

    button()?.click();
    await Promise.resolve();

    http.expectNone({ method: 'DELETE', url: '/api/memory/record' });
  });

  it('says so when the deletion fails', async () => {
    const { fixture, http, element, button } = render(3);

    button()?.click();
    await Promise.resolve();
    http.expectOne({ method: 'DELETE', url: '/api/memory/record' }).flush(null, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();

    expect(element.querySelector('#ratio-action-record-error')).not.toBeNull();
    expect(button()?.disabled).toBe(false);
  });
});
