// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { SessionStateService } from '@cogiart/common/auth';
import { TOAST_ERROR, TOAST_ERROR_DISMISS_MS, TOAST_STACK_LIMIT, TOAST_SUCCESS, TOAST_SUCCESS_DISMISS_MS } from '../../domain/constants/toast.constants';
import { ToastService } from './toast.service';

describe('ToastService', () => {
  let service: ToastService;
  let sessionState: ReturnType<typeof signal<{ state: string } | null>>;

  beforeEach(() => {
    vi.useFakeTimers();
    sessionState = signal<{ state: string } | null>({ state: 'SignedIn' });
    TestBed.configureTestingModule({ providers: [{ provide: SessionStateService, useValue: { state: sessionState } }] });
    service = TestBed.inject(ToastService);
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('starts empty', () => {
    expect(service.toasts()).toEqual([]);
  });

  it('shows a success toast with the given text and the success kind', () => {
    service.showSuccess('Gespeichert.');
    expect(service.toasts().map((toast) => [toast.text, toast.kind])).toEqual([['Gespeichert.', TOAST_SUCCESS]]);
  });

  it('shows an error toast with the error kind', () => {
    service.showError('Fehler.');
    expect(service.toasts().map((toast) => [toast.text, toast.kind])).toEqual([['Fehler.', TOAST_ERROR]]);
  });

  it('gives every toast its own id', () => {
    service.showSuccess('A');
    service.showSuccess('B');
    const [first, second] = service.toasts();
    expect(first.id).not.toBe(second.id);
  });

  it('ignores an empty text and a text that is already shown', () => {
    service.showSuccess('');
    service.showSuccess('Same');
    service.showError('Same');
    expect(service.toasts().length).toBe(1);
  });

  it('removes a success toast after its dismiss time and not before', () => {
    service.showSuccess('Weg');
    vi.advanceTimersByTime(TOAST_SUCCESS_DISMISS_MS - 1);
    expect(service.toasts().length).toBe(1);
    vi.advanceTimersByTime(1);
    expect(service.toasts()).toEqual([]);
  });

  it('keeps an error longer than a success', () => {
    expect(TOAST_ERROR_DISMISS_MS).toBeGreaterThan(TOAST_SUCCESS_DISMISS_MS);
    service.showError('Fehler.');
    vi.advanceTimersByTime(TOAST_SUCCESS_DISMISS_MS);
    expect(service.toasts().length).toBe(1);
    vi.advanceTimersByTime(TOAST_ERROR_DISMISS_MS - TOAST_SUCCESS_DISMISS_MS);
    expect(service.toasts()).toEqual([]);
  });

  it('removes a toast by id and leaves the others', () => {
    service.showSuccess('A');
    service.showSuccess('B');
    service.remove(service.toasts()[0].id);
    expect(service.toasts().map((toast) => toast.text)).toEqual(['B']);
  });

  it('tolerates removing an unknown id', () => {
    service.showSuccess('A');
    service.remove('unknown');
    expect(service.toasts().length).toBe(1);
  });

  it('does not run the dismiss timer of a toast that was removed already', () => {
    service.showSuccess('A');
    const id = service.toasts()[0].id;
    service.remove(id);
    service.showSuccess('B');
    vi.advanceTimersByTime(TOAST_SUCCESS_DISMISS_MS - 1);
    service.showSuccess('A');
    vi.advanceTimersByTime(1);
    expect(service.toasts().map((toast) => toast.text)).toEqual(['A']);
  });

  it('shows at most the stack limit and pushes the oldest out', () => {
    for (let index = 0; index <= TOAST_STACK_LIMIT; index++) {
      service.showSuccess('Toast ' + index);
    }
    const texts = service.toasts().map((toast) => toast.text);
    expect(texts.length).toBe(TOAST_STACK_LIMIT);
    expect(texts[0]).toBe('Toast 1');
    expect(texts.at(-1)).toBe('Toast ' + TOAST_STACK_LIMIT);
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
