// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The line or collecting card for a conversation's further proposals stands only once, under the newest run that has it; a newer run
 * without it leaves it where it is, and a newest one at 0 (also of an unavailable store) shows none. An answered, lapsed or refused card
 * reads the holding run again, once; a frame's chat window and the panel inside the client have no link.
 */
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { By } from '@angular/platform-browser';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { TranslateModule } from '@ngx-translate/core';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { PANEL_URL } from '../../../domain/constants/app-paths.constants';
import { EMPTY_RUN_MEMORY } from '../../../domain/constants/memory.constants';
import { RunMemory } from '../../../domain/models/memory/run-memory.interface';
import { RunView } from '../../../domain/models/runs/run-view.interface';
import { fakeSpeechOutput, speechOutputProvider } from '../../../testing/fake-speech-output.testing';
import { hostedShellHost } from '../../../testing/shell-host.testing';
import { memoryCandidate } from '../../../testing/memory-fixtures.testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { RunMemoryComponent } from '../../workplace/main/run-memory/run-memory.component';
import { answeredRun, RUN_A, RUN_B } from '../../../testing/run-fixtures.testing';
import { ConversationLogComponent } from './conversation-log.component';

describe('the further proposals of a conversation in the log', () => {
  const run = (id: string, sequence: number, memory: Partial<RunMemory>): RunView => ({
    ...answeredRun(id, sequence),
    conversationId: RUN_A,
    memory: { ...EMPTY_RUN_MEMORY, state: 'Done', ...memory },
  });

  function show(...runs: RunView[]): string[] {
    TestBed.configureTestingModule({
      imports: [ConversationLogComponent, TranslateModule.forRoot()],
      providers: [provideHttpClient(), provideHttpClientTesting(), speechOutputProvider(fakeSpeechOutput()), provideRouter([]), RunConversationService],
    });
    const fixture = TestBed.createComponent(ConversationLogComponent);
    const conversation = TestBed.inject(RunConversationService);
    runs.forEach((view) => conversation.append(view));
    TestBed.tick();
    fixture.detectChanges();
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('ratio-run-memory'))
      .map((part) => Array.from(part.querySelectorAll('.ratio-run-memory-notice'), (notice) => notice.textContent?.trim() ?? '').find((text) => text.startsWith('ratio.memory.dose.')) ?? '')
      .filter((text) => text.startsWith('ratio.memory.dose.'));
  }

  it('shows it only under the newest run that has it', () => {
    expect(show(run(RUN_A, 1, { dose: 'Normal', doseCount: 1 }), run(RUN_B, 2, { dose: 'Many', doseCount: 6 }))).toEqual(['ratio.memory.dose.collect']);
  });

  it('keeps it where it is when a newer run has none', () => {
    expect(show(run(RUN_A, 1, { dose: 'Normal', doseCount: 3 }), run(RUN_B, 2, {}))).toEqual(['ratio.memory.dose.more']);
  });

  it('shows no older one when the newest is at 0', () => {
    expect(show(run(RUN_A, 1, { dose: 'Normal', doseCount: 3 }), run(RUN_B, 2, { dose: 'Many', doseCount: 0 }))).toEqual([]);
  });

  it('shows no older one when the store could not be read for the newest', () => {
    const unavailable = run(RUN_B, 2, { state: 'Unavailable', dose: 'Many', doseCount: 0 });

    expect(show(run(RUN_A, 1, { dose: 'Normal', doseCount: 3 }), unavailable)).toEqual([]);
  });

  it.each(['decided', 'refresh', 'lapse'] as const)('reads the holding run once after a card of an older run said %s', (said) => {
    TestBed.configureTestingModule({
      imports: [ConversationLogComponent, TranslateModule.forRoot()],
      providers: [...ratioTestProviders(), provideRouter([]), RunConversationService],
    });
    const fixture = TestBed.createComponent(ConversationLogComponent);
    const conversation = TestBed.inject(RunConversationService);
    conversation.append(run(RUN_A, 1, { offered: [memoryCandidate()] }));
    conversation.append(run(RUN_B, 2, { dose: 'Many', doseCount: 6 }));
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const reads = (id: string) => http.match((request) => request.url === '/api/runs/' + id).length;

    fixture.debugElement.queryAll(By.directive(RunMemoryComponent))[0].componentInstance[said].emit();

    expect(reads(RUN_B)).toBe(1);
    expect(reads(RUN_A)).toBe(said === 'refresh' ? 1 : 0);
  });

  it.each([
    { place: 'the chat window of a frame', providers: [{ provide: KC_FRAME_OUTSIDE, useValue: { chat: {} } }], url: '/', linked: false },
    { place: 'the panel inside the client', providers: [hostedShellHost()], url: PANEL_URL, linked: false },
    { place: 'the main window of the client', providers: [hostedShellHost()], url: '/ratio', linked: true },
    { place: 'the panel of a browser', providers: [], url: PANEL_URL, linked: true },
  ])('links to the memory page or not in $place', ({ providers, url, linked }) => {
    TestBed.configureTestingModule({
      imports: [ConversationLogComponent, TranslateModule.forRoot()],
      providers: [...ratioTestProviders(), provideRouter([]), RunConversationService, ...providers],
    });
    Object.defineProperty(TestBed.inject(Router), 'url', { get: () => url });
    const fixture = TestBed.createComponent(ConversationLogComponent);
    TestBed.inject(RunConversationService).append(run(RUN_A, 1, { dose: 'Many', doseCount: 6 }));
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('a.ratio-run-memory-open') !== null).toBe(linked);
  });
});
