// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The quiet line under a warning that was to be read aloud but was not heard, with the button that reads it (and, meanwhile, stops).
 * It goes once the warning was played, and shows nothing for any other run. The reading ends when the warning leaves the window (a new
 * conversation, another page).
 * @param run - The run the warning belongs to
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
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

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      if (this.unheard.reading(this.run().id)) this.unheard.stopReading();
    });
  }
}
