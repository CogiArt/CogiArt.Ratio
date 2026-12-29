// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The line or collecting card for a conversation's further proposals stands only once, under the newest run that has it; a newer run
 * without it leaves it where it is, and a newest one at 0 shows none.
 */
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { EMPTY_RUN_MEMORY } from '../../../domain/constants/memory.constants';
import { RunMemory } from '../../../domain/models/memory/run-memory.interface';
import { RunView } from '../../../domain/models/runs/run-view.interface';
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
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), RunConversationService],
    });
    const fixture = TestBed.createComponent(ConversationLogComponent);
    const conversation = TestBed.inject(RunConversationService);
    runs.forEach((view) => conversation.append(view));
    TestBed.tick();
    fixture.detectChanges();
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('ratio-run-memory'))
      .map((part) => part.querySelector('.ratio-run-memory-notice')?.textContent?.trim() ?? '')
      .filter((text) => text.length > 0);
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
});
