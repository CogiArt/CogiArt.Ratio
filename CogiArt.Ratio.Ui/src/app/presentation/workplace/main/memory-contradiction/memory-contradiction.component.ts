// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The hint under an item the owner's command stored that may contradict an earlier entry: the earlier sentence, the earlier entry as it
 * is stored and, after both, a button that withdraws the earlier entry by the existing route. Nothing has to be answered.
 * @param hint - The earlier entry and the owner's sentence it came from
 * @param withdrawn - Emits the overview the server answered with once the earlier entry is withdrawn
 * @param missing - Emits when the earlier entry is no longer there to withdraw (HTTP 404), so the hint leaves
 * @param outdated - Emits when the earlier entry reads differently by now; nothing was withdrawn and the hint has to be read again
 * @param started - Emits when the withdrawal is sent, so a run can drop an earlier lapse notice
 * @param busy - True while the withdrawal is on its way
 * @param errorKey - The i18n key of the last refusal, or null
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { KcRefuseHeldKeyDirective } from '@cogiart/common/core';
import { TranslateModule } from '@ngx-translate/core';
import { OpeningHoldService } from '../../../../application/conversations/opening-hold.service';
import { isMissing, memoryErrorKey } from '../../../../application/memory/memory-error.helper';
import { MemoryItemChangedError } from '../../../../application/memory/memory-item-changed.error';
import { MemoryService } from '../../../../application/memory/memory.service';
import { MemoryContradiction } from '../../../../domain/models/memory/memory-contradiction.interface';
import { MemoryOverview } from '../../../../domain/models/memory/memory-overview.interface';

@Component({
  selector: 'ratio-memory-contradiction',
  imports: [TranslateModule, KcRefuseHeldKeyDirective],
  templateUrl: './memory-contradiction.component.html',
  styleUrl: './memory-contradiction.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MemoryContradictionComponent {
  private readonly service = inject(MemoryService);
  private readonly destroyRef = inject(DestroyRef);
  readonly openingHeld = inject(OpeningHoldService).held;

  readonly hint = input.required<MemoryContradiction>();
  readonly withdrawn = output<MemoryOverview>();
  readonly missing = output<void>();
  readonly outdated = output<void>();
  readonly started = output<void>();
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);

  withdraw(): void {
    this.started.emit();
    this.busy.set(true);
    this.errorKey.set(null);
    this.service
      .withdrawItem(this.hint().oldItemId, this.hint().oldText)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (overview) => {
          this.busy.set(false);
          this.withdrawn.emit(overview);
        },
        error: (error: unknown) => {
          this.busy.set(false);
          this.errorKey.set(memoryErrorKey(error));
          if (error instanceof MemoryItemChangedError) {
            this.outdated.emit();
          }
          if (isMissing(error)) {
            this.missing.emit();
          }
        },
      });
  }
}
