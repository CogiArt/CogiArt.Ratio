// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { SessionStateService } from '@cogiart/common/auth';
import { TranslateService } from '@ngx-translate/core';
import { TOAST_ERROR, TOAST_SUCCESS } from '../../domain/constants/toast.constants';
import { RatioNotifier } from './ratio-notifier';
import { ToastService } from './toast.service';

describe('RatioNotifier', () => {
  const create = () => {
    const translate = { instant: vi.fn((key: string) => 'T:' + key) };
    TestBed.configureTestingModule({
      providers: [
        { provide: SessionStateService, useValue: { state: signal({ state: 'SignedIn' }) } },
        { provide: TranslateService, useValue: translate },
      ],
    });
    return { notifier: TestBed.inject(RatioNotifier), toast: TestBed.inject(ToastService), translate };
  };

  it('shows an error key as an error toast in the current language', () => {
    const { notifier, toast, translate } = create();
    notifier.error('ratio.some.error');
    expect(translate.instant).toHaveBeenCalledWith('ratio.some.error');
    expect(toast.toasts().map((entry) => [entry.text, entry.kind])).toEqual([['T:ratio.some.error', TOAST_ERROR]]);
  });

  it('shows a success key as a success toast in the current language', () => {
    const { notifier, toast } = create();
    notifier.success('common.saved');
    expect(toast.toasts().map((entry) => [entry.text, entry.kind])).toEqual([['T:common.saved', TOAST_SUCCESS]]);
  });

  it('defines every method of the library contract', () => {
    const { notifier } = create();
    expect(typeof notifier.error).toBe('function');
    expect(typeof notifier.success).toBe('function');
  });
});
