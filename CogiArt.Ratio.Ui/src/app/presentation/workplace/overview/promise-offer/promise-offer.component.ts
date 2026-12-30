// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Today's offer of help on the start page: what the owner said, told as one question with Yes and Rather not. Nothing without an offer.
 * Asking the server notes that the offer was made. Yes writes nothing: it leads to the conversation, which shows what would be sent;
 * the question stays here until a run or a No answers it.
 * @param dismissed - The question went away after a Rather not while the focus was in it
 */
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, inject, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { HelpRequestService } from '../../../../application/promises/help-request.service';
import { PromisesService } from '../../../../application/promises/promises.service';
import {
  HELP_QUESTION_DATE_KEY,
  HELP_QUESTION_WEEKDAY_KEY,
  HELP_WEEKDAY_DAYS,
} from '../../../../domain/constants/promise.constants';
import { calendarDaysSince } from '../../../../domain/helpers/calendar-days-since.helper';
import { PromiseOffer } from '../../../../domain/models/promises/promise-offer.interface';
import { formatDay } from '../../../shared/format-day.helper';
import { uiLanguage } from '../../../shared/ui-language.helper';

@Component({
  selector: 'ratio-promise-offer',
  imports: [TranslateModule],
  templateUrl: './promise-offer.component.html',
  styleUrl: './promise-offer.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PromiseOfferComponent {
  private readonly service = inject(PromisesService);
  private readonly help = inject(HelpRequestService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private turn = 0;

  readonly dismissed = output<void>();

  protected readonly language = uiLanguage();
  protected readonly offer = signal<PromiseOffer | null>(null);
  protected readonly busy = signal(false);
  protected readonly failed = signal(false);

  constructor() {
    this.reload();
  }

  reload(): void {
    if (this.busy()) return;

    const turn = ++this.turn;
    this.service
      .offer()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (offer) => {
          if (turn === this.turn) this.offer.set(offer);
        },
        error: () => {
          if (turn === this.turn) this.offer.set(null);
        },
      });
  }

  protected accept(offer: PromiseOffer): void {
    if (!this.busy()) this.help.ask({ promiseId: offer.promiseId, matter: offer.matter, quote: offer.quote });
  }

  protected decline(event: MouseEvent, offer: PromiseOffer): void {
    // The second click of a double click is no second answer. A key press counts no clicks.
    if (this.busy() || event.detail > 1) return;

    this.turn++;
    this.busy.set(true);
    this.failed.set(false);
    this.service
      .declineOffer(offer.promiseId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.busy.set(false);
          const held = this.host.nativeElement.contains(this.host.nativeElement.ownerDocument.activeElement);
          this.offer.set(null);
          if (held) this.dismissed.emit();
        },
        error: () => {
          this.busy.set(false);
          this.failed.set(true);
          this.reload();
        },
      });
  }

  protected questionKey(offer: PromiseOffer): string {
    return this.saidThisWeek(offer) ? HELP_QUESTION_WEEKDAY_KEY : HELP_QUESTION_DATE_KEY;
  }

  protected day(offer: PromiseOffer): string {
    return this.saidThisWeek(offer)
      ? new Intl.DateTimeFormat(this.language(), { weekday: 'long' }).format(new Date(offer.saidUtc))
      : formatDay(offer.saidUtc, this.language());
  }

  private saidThisWeek(offer: PromiseOffer): boolean {
    const days = calendarDaysSince(new Date(offer.saidUtc), new Date());
    return days > 0 && days <= HELP_WEEKDAY_DAYS;
  }
}
