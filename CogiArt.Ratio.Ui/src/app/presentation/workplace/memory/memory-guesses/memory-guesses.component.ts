// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The part of the memory page with what Ratio guesses comes back after a longer time: one card per shown guess, nothing while there is
 * none. It loads the guesses when it appears.
 * @param kept - Emits the memory overview after the owner said yes to a guess
 * @param missed - Emits when an answer met a guess that is not there any more
 */
import { ChangeDetectionStrategy, Component, inject, OnInit, output } from '@angular/core';
import { KcSectionHeaderComponent } from '@cogiart/common/frame';
import { TranslateModule } from '@ngx-translate/core';
import { LongTurnStore } from '../../../../application/memory/long-turn.store';
import { MemoryOverview } from '../../../../domain/models/memory/memory-overview.interface';
import { GuessCardComponent } from '../guess-card/guess-card.component';

@Component({
  selector: 'ratio-memory-guesses',
  imports: [TranslateModule, KcSectionHeaderComponent, GuessCardComponent],
  templateUrl: './memory-guesses.component.html',
  styleUrl: './memory-guesses.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MemoryGuessesComponent implements OnInit {
  readonly store = inject(LongTurnStore);
  readonly kept = output<MemoryOverview>();
  readonly missed = output();

  ngOnInit(): void {
    this.store.loadGuesses();
  }
}
