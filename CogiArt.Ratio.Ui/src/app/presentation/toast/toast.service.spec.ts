// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { SessionStateService } from '@cogiart/common/auth';
import { ToastService } from './toast.service';

describe('ToastService', () => {
  let service: ToastService;
  let sessionState: ReturnType<typeof signal<{ state: string } | null>>;

  beforeEach(() => {
    sessionState = signal<{ state: string } | null>({ state: 'SignedIn' });
    TestBed.configureTestingModule({ providers: [{ provide: SessionStateService, useValue: { state: sessionState } }] });
    service = TestBed.inject(ToastService);
  });

  it('shows a confirmation as a message and an error as an alarm', () => {
    service.showSuccess('Gespeichert.');
    service.showError('Fehler.');

    expect(service.toasts().map((toast) => [toast.text, toast.kind])).toEqual([
      ['Gespeichert.', 'message'],
      ['Fehler.', 'alarm'],
    ]);
  });

  it('empties the stack when the session ends, because a toast can carry personal text', () => {
    service.showSuccess('A');
    service.showError('B');
    TestBed.tick();

    sessionState.set({ state: 'SignedOut' });
    TestBed.tick();

    expect(service.toasts()).toEqual([]);
  });
});
