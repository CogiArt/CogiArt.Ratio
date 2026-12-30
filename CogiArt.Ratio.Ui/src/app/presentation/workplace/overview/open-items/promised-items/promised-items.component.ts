// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The group "Promised by you" in "Still open": the promises the daily search found, each with the owner's words and the way to their
 * conversation, ended ones with undo. It reads and writes on its own and shows nothing while there is no line. Matter and words are
 * shown as plain text.
 * An open line also has the quiet button that asks for help with it.
 * @param decided - A click on a line was answered
 * @param openCount - The number of open promises, after every answer; null when they could not be read
 * @param vanished - The group vanished after a click while the focus was in it
 */
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, inject, output, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { HelpRequestService } from '../../../../../application/promises/help-request.service';
import { PromisesService } from '../../../../../application/promises/promises.service';
import { RATIO_URL } from '../../../../../domain/constants/app-paths.constants';
import { CONVERSATION_PARAMETER } from '../../../../../domain/constants/conversation.constants';
import { OPEN_ITEMS_FAILED_KEY } from '../../../../../domain/constants/open-items.constants';
import { PROMISE_END_KEYS, PromiseDecision } from '../../../../../domain/constants/promise.constants';
import { isOverdue } from '../../../../../domain/helpers/open-items.helper';
import { PromiseLine } from '../../../../../domain/models/promises/promise-line.interface';
import { PromiseState } from '../../../../../domain/models/promises/promise-state.interface';
import { formatDay } from '../../../../shared/format-day.helper';
import { uiLanguage } from '../../../../shared/ui-language.helper';

@Component({
  selector: 'ratio-promised-items',
  imports: [TranslateModule, RouterLink],
  templateUrl: './promised-items.component.html',
  styleUrl: './promised-items.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PromisedItemsComponent {
  private readonly service = inject(PromisesService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly help = inject(HelpRequestService);

  readonly decided = output<void>();

  readonly openCount = output<number | null>();
  readonly vanished = output<void>();

  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');
  private turn = 0;

  protected readonly language = uiLanguage();
  protected readonly lines = signal<readonly PromiseLine[]>([]);
  protected readonly failed = signal(false);
  protected readonly busy = signal(false);
  protected readonly failedKey = OPEN_ITEMS_FAILED_KEY;
  protected readonly endKeys = PROMISE_END_KEYS;
  protected readonly ratioUrl = RATIO_URL;

  constructor() {
    this.reload();
  }

  /** An error shown stays until the lines were read, so the group does not vanish meanwhile. */
  reload(): void {
    if (this.busy()) return;

    this.read(true);
  }

  /** A refused click means the line may be gone, so the error stays and the lines are read anew. */
  protected decide(event: MouseEvent, line: PromiseLine, decision: PromiseDecision): void {
    // The second click of a double click would hit the line that moved up. A key press counts no clicks.
    if (this.busy() || event.detail > 1) return;

    this.turn++;
    this.busy.set(true);
    this.failed.set(false);
    this.service
      .decide(line.id, decision)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (state) => {
          this.busy.set(false);
          const held = this.focusIsHere();
          this.failed.set(false);
          this.show(state);
          this.decided.emit();
          if (!held) return;
          if (state.lines.length === 0) this.vanished.emit();
          else this.heading()?.nativeElement.focus({ preventScroll: true });
        },
        error: () => {
          this.busy.set(false);
          this.failed.set(true);
          if (this.focusIsHere()) this.heading()?.nativeElement.focus({ preventScroll: true });
          this.read(false);
        },
      });
  }

  protected askForHelp(line: PromiseLine): void {
    this.help.ask({ promiseId: line.id, matter: line.matter, quote: line.quote });
  }

  protected conversationQuery(line: PromiseLine): Record<string, string | null> {
    return { [CONVERSATION_PARAMETER]: line.conversationId };
  }

  protected overdue(line: PromiseLine): boolean {
    return isOverdue(line.dueOn, new Date());
  }

  protected day(value: string): string {
    return formatDay(value, this.language());
  }

  private read(clearsError: boolean): void {
    const turn = ++this.turn;
    this.service
      .read()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (state) => {
          if (turn !== this.turn) return;
          if (clearsError) this.failed.set(false);
          this.show(state);
        },
        error: () => {
          if (turn !== this.turn) return;
          this.failed.set(true);
          this.openCount.emit(null);
        },
      });
  }

  private focusIsHere(): boolean {
    const active = this.host.nativeElement.ownerDocument.activeElement;
    return active === null || active === this.host.nativeElement.ownerDocument.body || this.host.nativeElement.contains(active);
  }

  private show(state: PromiseState): void {
    this.lines.set(state.lines);
    this.openCount.emit(state.lines.filter((line) => line.end === null).length);
  }
}
