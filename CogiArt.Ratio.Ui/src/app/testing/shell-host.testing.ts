// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Stand-ins for specs that run a page inside the client shell: KcShellHostService answering hosted and a ShellSignalService whose
 * signals are spies, so no spec ever navigates the test window.
 */
import { signal } from '@angular/core';
import { Provider } from '@angular/core';
import { KcShellHostService } from '@cogiart/common/core';
import { ShellSignalService } from '../application/shell/shell-signal.service';

export function fakeShellSignals() {
  return {
    ready: vi.fn(),
    close: vi.fn(),
    closePanel: vi.fn(),
    escape: vi.fn(),
    sent: vi.fn(),
    login: vi.fn(),
    toggleAnswer: vi.fn(),
    openSettings: vi.fn(),
    drag: vi.fn(),
    resetMicPermission: vi.fn(),
    openMicPrivacy: vi.fn(),
  };
}

export const hostedShellHost = (): Provider => ({ provide: KcShellHostService, useValue: { isHosted: signal(true), contract: signal(1) } });

export const shellSignalsProvider = (signals: ReturnType<typeof fakeShellSignals>): Provider => ({ provide: ShellSignalService, useValue: signals });
