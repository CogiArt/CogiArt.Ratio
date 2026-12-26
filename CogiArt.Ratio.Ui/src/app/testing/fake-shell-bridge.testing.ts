// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Stand-in for KcShellBridgeService of a client shell with contract 2: it lists the three apps as a roles message would, records the
 * reserved navigations instead of loading them and lets a spec post the shell's messages.
 */
import { signal } from '@angular/core';
import { KcShellBridgeService, KcShellMessage, KcShellRole } from '@cogiart/common/core';

export const SHELL_ROLES: readonly KcShellRole[] = [
  { role: 'listen', name: 'Auditus', state: 'answers', handover: true },
  { role: 'write', name: 'Dictor', state: 'answers', handover: true },
  { role: 'conduct', name: 'Ratio', state: 'answers', handover: true },
];

export function fakeShellBridge() {
  const listening = signal(false);
  const listeners = new Set<(message: KcShellMessage) => void>();
  const navigations: string[] = [];
  const switches = signal(false);
  return {
    listening,
    self: signal<'conduct' | null>('conduct'),
    roles: signal<readonly KcShellRole[] | null>(SHELL_ROLES),
    start: () => listening.set(true),
    switches,
    switchesRole: () => switches(),
    oneBar: () => false,
    opensItems: () => false,
    hasHouse: () => false,
    passesSignIn: () => false,
    nav: signal(null),
    navigate: (path: string) => void navigations.push(path),
    origin: () => 'http://127.0.0.1:5100',
    onMessage: (listener: (message: KcShellMessage) => void) => {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
    navigations,
    post: (message: KcShellMessage) => listeners.forEach((listener) => listener(message)),
  };
}

export const shellBridgeProvider = (bridge: ReturnType<typeof fakeShellBridge>) => ({ provide: KcShellBridgeService, useValue: bridge });
