// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Stand-in for the voice of CogiArt.Common (SpeechOutputController) in specs: nothing is synthesised or played, what the app asked
 * the voice to say is recorded (an answer in one piece per utterance, a read text) and stop calls are counted. Nothing ever speaks, so
 * nothing can be added to it.
 */
import { signal } from '@angular/core';
import { SpeechAnswerEvent, SpeechOutputController } from '@cogiart/common/speech';

export function fakeSpeechOutput(spokenReplies = true) {
  const enabled = signal(spokenReplies);
  const speaking = signal(false);
  const spoken: string[] = [];
  const read: string[] = [];
  let buffer = '';
  return {
    enabled,
    speaking,
    answering: signal(false),
    failureKey: signal<string | null>(null),
    spoken,
    read,
    said: () => [...spoken, ...read],
    prepare: vi.fn(),
    stop: vi.fn(),
    refresh: vi.fn(),
    answer: vi.fn((event: SpeechAnswerEvent) => {
      if (event.kind === 'begin') buffer = '';
      if (event.kind === 'text') buffer += event.text;
      if (event.kind === 'end') spoken.push(buffer);
    }),
    append: vi.fn(() => false),
    readAutomatically: vi.fn((_key: string, text: string) => {
      read.push(text);
      return Promise.resolve(true);
    }),
  };
}

export const speechOutputProvider = (output: ReturnType<typeof fakeSpeechOutput>) => ({ provide: SpeechOutputController, useValue: output });
