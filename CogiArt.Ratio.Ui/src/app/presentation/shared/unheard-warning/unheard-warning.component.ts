// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The quiet line under a warning that was to be read aloud but was not heard, with the button that reads it (and, meanwhile, stops).
 * It goes once the warning was played, and shows nothing for any other run. In a window that does not
 * read the answers itself it also marks a warning that comes to the run after the button read the others.
 * @param run - The run the warning belongs to
 */
import { ChangeDetectionStrategy, Component, effect, inject, input, untracked } from '@angular/core';
import { KcShellHostService } from '@cogiart/common/core';
import { TranslateModule } from '@ngx-translate/core';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { SpokenAnswerService } from '../../../application/speech/spoken-answer.service';
import { UnheardWarningsService } from '../../../application/speech/unheard-warnings.service';
import { SPOKEN_KEYS } from '../../../domain/constants/voice.constants';
import { RunView } from '../../../domain/models/runs/run-view.interface';

@Component({
  selector: 'ratio-unheard-warning',
  imports: [TranslateModule],
  templateUrl: './unheard-warning.component.html',
  styleUrl: './unheard-warning.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UnheardWarningComponent {
  protected readonly unheard = inject(UnheardWarningsService);
  protected readonly keys = SPOKEN_KEYS;

  readonly run = input.required<RunView>();

  private readonly conversation = inject(RunConversationService);

  /** Asked of the conversation: this line is drawn anew when a further warning comes, and the reading goes on. */
  protected readonly current = (): RunView => {
    const run = this.run();
    return this.conversation.runs().find((shown) => shown.id === run.id) ?? run;
  };

  constructor() {
    const hosted = inject(KcShellHostService).isHosted;
    const readsAnswers = inject(SpokenAnswerService, { optional: true }) !== null;
    effect(() => {
      const run = this.run();
      if (!readsAnswers || hosted()) untracked(() => this.unheard.noteLater(run));
    });
  }
}
