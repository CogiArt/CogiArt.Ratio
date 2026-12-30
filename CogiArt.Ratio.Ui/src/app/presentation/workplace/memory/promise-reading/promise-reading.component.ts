// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The card of the daily search for promises on the memory page: what it does and that sensitive messages are sent too (both said before
 * it is switched on), who receives them, since when it is on, the last round, what was not kept or left over, the hint to switch off and
 * the halt. The switch acts only on the owner's click and shows only what the server answered; without a read state there is no switch.
 * Below stands the switch of the offers of help: off by default, usable only while the search is on, with the hint that offers come
 * rarer and the halt.
 * @param busy - True while a change is on its way
 * @param failed - True after a change failed
 */
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  Injector,
  OnInit,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { KcRefuseHeldKeyDirective } from '@cogiart/common/core';
import { KcSectionHeaderComponent } from '@cogiart/common/frame';
import { TranslateModule } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { PromisesService } from '../../../../application/promises/promises.service';
import { PromiseState } from '../../../../domain/models/promises/promise-state.interface';
import { uiLanguage } from '../../../shared/ui-language.helper';

@Component({
  selector: 'ratio-promise-reading',
  imports: [TranslateModule, KcSectionHeaderComponent, KcRefuseHeldKeyDirective],
  templateUrl: './promise-reading.component.html',
  styleUrl: './promise-reading.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PromiseReadingComponent implements OnInit {
  private readonly service = inject(PromisesService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly box = viewChild<ElementRef<HTMLInputElement>>('box');
  private readonly language = uiLanguage();
  private turn = 0;

  readonly state = signal<PromiseState | null>(null);
  readonly loadFailed = signal(false);
  readonly busy = signal(false);
  readonly failed = signal(false);
  readonly since = computed(() => this.moment(this.state()?.sinceUtc ?? null));
  readonly lastRound = computed(() => this.moment(this.state()?.lastRoundUtc ?? null));

  ngOnInit(): void {
    this.load();
  }

  toggle(event: Event): void {
    const box = event.target as HTMLInputElement;
    const on = box.checked;
    box.checked = !on;
    this.switchTo(on);
  }

  /** The button goes away with the hint, so the focus moves to the switch once that can take it again. */
  turnOff(): void {
    this.switchTo(false, () => afterNextRender(() => this.box()?.nativeElement.focus(), { injector: this.injector }));
  }

  toggleOffers(event: Event): void {
    const box = event.target as HTMLInputElement;
    const on = box.checked;
    box.checked = !on;
    this.change(this.service.switchOffersTo(on));
  }

  switchTo(on: boolean, done?: () => void): void {
    this.change(this.service.switchTo(on), done);
  }

  private change(request: Observable<PromiseState>, done?: () => void): void {
    this.turn++;
    this.busy.set(true);
    this.failed.set(false);
    request
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (state) => {
          this.busy.set(false);
          this.show(state);
          done?.();
        },
        error: () => {
          this.busy.set(false);
          this.failed.set(true);
          this.load();
        },
      });
  }

  private load(): void {
    const turn = ++this.turn;
    this.service
      .read()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (state) => {
          if (turn === this.turn) this.show(state);
        },
        error: () => {
          if (turn !== this.turn) return;
          this.state.set(null);
          this.loadFailed.set(true);
        },
      });
  }

  private show(state: PromiseState): void {
    this.state.set(state);
    this.loadFailed.set(false);
  }

  private moment(utc: string | null): string | null {
    return utc === null ? null : new Intl.DateTimeFormat(this.language(), { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(utc));
  }
}
