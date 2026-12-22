// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { KcShellHostService } from '@cogiart/common/core';
import { ShellSignalService } from './shell-signal.service';

const RUN_ID = '0b6e11aa-22bb-43cc-84dd-55ee66ff7788';

const SIGNALS: readonly [string, (signals: ShellSignalService) => void, string][] = [
  ['ready', (signals) => signals.ready(), '/bar/__ready?contract=1'],
  ['close', (signals) => signals.close(), '/bar/__close'],
  ['escape', (signals) => signals.escape(), '/bar/__escape'],
  ['sent', (signals) => signals.sent(RUN_ID), `/bar/__sent?orderId=${RUN_ID}`],
  ['login', (signals) => signals.login(), '/bar/__login'],
  ['toggleAnswer', (signals) => signals.toggleAnswer(), '/bar/__toggle-answer'],
  ['openSettings', (signals) => signals.openSettings(), '/bar/__settings'],
  ['drag', (signals) => signals.drag(), '/bar/__drag'],
  ['resetMicPermission', (signals) => signals.resetMicPermission(), '/__shell/mic-reset'],
  ['closePanel', (signals) => signals.closePanel(), '/panel/__close'],
  ['openMicPrivacy', (signals) => signals.openMicPrivacy(), '/__shell/mic-privacy'],
];

describe('ShellSignalService', () => {
  const assign = vi.fn();

  function service(hosted: boolean): ShellSignalService {
    TestBed.configureTestingModule({
      providers: [
        { provide: DOCUMENT, useValue: { defaultView: { location: { assign } } } },
        { provide: KcShellHostService, useValue: { isHosted: signal(hosted) } },
      ],
    });
    return TestBed.inject(ShellSignalService);
  }

  beforeEach(() => assign.mockClear());

  it.each(SIGNALS)('%s is a page navigation to the reserved path when hosted', (_name, send, url) => {
    send(service(true));

    expect(assign.mock.calls).toEqual([[url]]);
  });

  it.each(SIGNALS)('%s never leaves the page when not hosted', (_name, send) => {
    send(service(false));

    expect(assign).not.toHaveBeenCalled();
  });
});
