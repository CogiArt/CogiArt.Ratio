// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The part of the memory page with the habits Ratio supposes: one card per shown habit, nothing while there is none. It loads the state
 * the switch below the lists shows too.
 * @param kept - Emits the memory overview after the owner said yes to a habit
 * @param missed - Emits when an answer met a habit that is not there any more
 */
import { ChangeDetectionStrategy, Component, inject, OnInit, output } from '@angular/core';
import { KcSectionHeaderComponent } from '@cogiart/common/frame';
import { TranslateModule } from '@ngx-translate/core';
import { HabitStore } from '../../../../application/memory/habit.store';
import { MemoryOverview } from '../../../../domain/models/memory/memory-overview.interface';
import { HabitCardComponent } from '../habit-card/habit-card.component';

@Component({
  selector: 'ratio-memory-habits',
  imports: [TranslateModule, KcSectionHeaderComponent, HabitCardComponent],
  templateUrl: './memory-habits.component.html',
  styleUrl: './memory-habits.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MemoryHabitsComponent implements OnInit {
  readonly store = inject(HabitStore);
  readonly kept = output<MemoryOverview>();
  readonly missed = output();

  ngOnInit(): void {
    this.store.load();
  }
}
