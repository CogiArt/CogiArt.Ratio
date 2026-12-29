// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ConversationsStore } from '../../../../application/conversations/conversations.store';
import { ratioTestProviders } from '../../../../testing/ratio-test-providers.testing';
import { NewConversationQuestionService } from '../../../shared/new-conversation-question.service';
import { ConversationListComponent } from './conversation-list.component';

const conversation = (id: string, status: string) => ({
  id,
  title: id,
  startedUtc: '2026-01-01T10:00:00Z',
  status,
  stopReason: 'None',
  asksToWrite: false,
  checkApps: [],
  somethingNotDone: false,
  waitingApp: null,
  decideByUtc: null,
  answer: 'Done.',
  searchText: id,
  current: false,
  closed: false,
});

describe('ConversationListComponent, deleting', () => {
  let confirmed: boolean;

  beforeEach(() => {
    confirmed = true;
    TestBed.configureTestingModule({
      imports: [ConversationListComponent],
      providers: [
        ...ratioTestProviders(),
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: NewConversationQuestionService, useValue: { askDelete: () => Promise.resolve(confirmed) } },
      ],
    });
  });

  const render = () => {
    const fixture = TestBed.createComponent(ConversationListComponent);
    const http = TestBed.inject(HttpTestingController);
    TestBed.inject(ConversationsStore).load();
    http.expectOne('/api/conversations').flush({ keptDays: 5, conversations: [conversation('a', 'Answered')] });
    const opened: unknown[] = [];
    const deleted: string[] = [];
    fixture.componentInstance.opened.subscribe((value) => opened.push(value));
    fixture.componentInstance.deleted.subscribe((value) => deleted.push(value));
    fixture.detectChanges();
    const button = (fixture.nativeElement as HTMLElement).querySelector('.ratio-conversation-delete') as HTMLButtonElement;
    return { fixture, http, opened, deleted, button };
  };

  it('asks, deletes the conversation without opening it and reads the list again', async () => {
    const { http, opened, deleted, button } = render();

    button.click();
    await Promise.resolve();
    http.expectOne({ method: 'DELETE', url: '/api/conversations/a' }).flush(null);

    expect(opened).toEqual([]);
    expect(deleted).toEqual(['a']);
    http.expectOne('/api/conversations').flush({ keptDays: 5, conversations: [] });
  });

  it('marks the current conversation and no other', () => {
    const { fixture, http } = render();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('.ratio-chip-current')).toBeNull();

    TestBed.inject(ConversationsStore).load();
    http.expectOne('/api/conversations').flush({ keptDays: 5, conversations: [{ ...conversation('a', 'Answered'), current: true }] });
    fixture.detectChanges();

    expect(element.querySelector('.ratio-chip-current')).not.toBeNull();
  });

  it('says how long conversations are kept, and names no number while that is not known', () => {
    const { fixture, http } = render();
    const kept = (): string | null | undefined => (fixture.nativeElement as HTMLElement).querySelector('#ratio-conversations-kept')?.textContent?.trim();
    expect(kept()).toBe('ratio.conversations.kept');

    TestBed.inject(ConversationsStore).load();
    http.expectOne('/api/conversations').flush({ keptDays: null, conversations: [] });
    fixture.detectChanges();

    expect(kept()).toBe('ratio.conversations.kept-unknown');
  });

  it('deletes nothing when the question is answered with no', async () => {
    confirmed = false;
    const { http, button } = render();

    button.click();
    await Promise.resolve();

    http.expectNone('/api/conversations/a');
  });
});
