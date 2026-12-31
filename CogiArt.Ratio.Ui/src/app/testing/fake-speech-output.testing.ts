// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Stand-in for the voice of CogiArt.Common (SpeechOutputController) in specs: nothing is synthesised or played, what the app asked
 * the voice to say is recorded (an answer in one piece per utterance, a read text) and stop calls are counted. Nothing ever speaks, so
 * nothing can be added to it, unless a spec lets append answer true. What was handed over counts as heard, unless a spec lets whenHeard
 * answer otherwise.
 */
import { computed, signal } from '@angular/core';
import { SpeechAnswerEvent, SpeechHeard, SpeechOutputController, VoiceStatus } from '@cogiart/common/speech';

export function fakeSpeechOutput(spokenReplies = true) {
  const enabled = signal(spokenReplies);
  const speaking = signal(false);
  const status = signal<VoiceStatus | null>({ ready: true, spokenReplies, reason: null } as VoiceStatus);
  const spoken: string[] = [];
  const read: string[] = [];
  let buffer = '';
  return {
    enabled,
    status,
    muted: computed(() => status()?.spokenReplies === false),
    readingKey: signal<string | null>(null),
    speaking,
    answering: signal(false),
    failureKey: signal<string | null>(null),
    spoken,
    read,
    said: () => [...spoken, ...read],
    prepare: vi.fn(),
    stop: vi.fn(),
    refresh: vi.fn(),
    refreshQuietly: vi.fn(),
    answer: vi.fn((event: SpeechAnswerEvent) => {
      if (event.kind === 'begin') buffer = '';
      if (event.kind === 'text') buffer += event.text;
      if (event.kind === 'end') spoken.push(buffer);
    }),
    append: vi.fn((_text: string) => false),
    whenHeard: vi.fn((): Promise<SpeechHeard> => Promise.resolve('played')),
    toggleRead: vi.fn(),
    readAutomatically: vi.fn((_key: string, text: string) => {
      read.push(text);
      return Promise.resolve(true);
    }),
  };
}

export const speechOutputProvider = (output: ReturnType<typeof fakeSpeechOutput>) => ({ provide: SpeechOutputController, useValue: output });
