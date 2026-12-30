// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Spec helper: a microphone that opens at once and hands back a short recording, so a spec can drive a real SpeechInputController
 * into recording, finish it and answer the transcription.
 */
import { signal } from '@angular/core';

export function fakeAudioCapture() {
  const session = signal<number | null>(null);
  return {
    start: vi.fn(async () => {
      session.set(1);
      return 'started';
    }),
    stop: vi.fn(() => {
      session.set(null);
      return { samples: new Float32Array(1600).fill(0.1), sampleRate: 16000, quiet: false };
    }),
    release: vi.fn(() => session.set(null)),
    keepAll: vi.fn(),
    roll: vi.fn(),
    attempt: vi.fn(() => 1),
    take: vi.fn(() => null),
    session,
    muted: signal(false),
    busy: vi.fn(() => session() !== null),
  };
}
