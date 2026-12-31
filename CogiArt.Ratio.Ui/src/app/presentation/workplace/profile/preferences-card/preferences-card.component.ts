// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The owner's preferences on the profile: the active memory items of the kind preference, to read, each with the
 * owner's own sentence and the version for the model; they are changed on the memory page, to which the card links.
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { KcSettingsCardComponent } from '@cogiart/common/frame';
import { TranslateModule } from '@ngx-translate/core';
import { memoryErrorKey } from '../../../../application/memory/memory-error.helper';
import { MemoryService } from '../../../../application/memory/memory.service';
import { MEMORY_URL } from '../../../../domain/constants/app-paths.constants';
import { ITEM_ACTIVE, PREFERENCE_KIND } from '../../../../domain/constants/memory.constants';
import { MemoryItem } from '../../../../domain/models/memory/memory-item.interface';

@Component({
  selector: 'ratio-preferences-card',
  imports: [TranslateModule, RouterLink, KcSettingsCardComponent],
  templateUrl: './preferences-card.component.html',
  styleUrl: './preferences-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PreferencesCardComponent implements OnInit {
  private readonly service = inject(MemoryService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly memoryUrl = MEMORY_URL;
  protected readonly items = signal<readonly MemoryItem[] | null>(null);
  protected readonly errorKey = signal<string | null>(null);
  protected readonly preferences = computed(
    () => this.items()?.filter((item) => item.status === ITEM_ACTIVE && item.kind === PREFERENCE_KIND && !item.isFact) ?? [],
  );

  ngOnInit(): void {
    this.service
      .overview()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (overview) => this.items.set(overview.items),
        error: (error: unknown) => this.errorKey.set(memoryErrorKey(error)),
      });
  }
}
