// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The list "Still open" of the start page: what waits in Dictor and Auditus as they said themselves, with "Done" and "Not needed any
 * more" per line, below it what is no longer followed (with undo) and how each app was read. Texts of the apps are shown as plain text;
 * lines of Dictor and Auditus have a link, built by the server. Alone it opens a new tab. Inside a frame around several apps it leads to the entry
 * inside that page, which a plain click moves there; inside the client shell a plain click asks the shell for the entry, where the shell
 * offers that, and the link stays for a refused jump. A click here changes nothing in the other apps. The owner's promises stand as a
 * group of their own with their own call (<ratio-promised-items>); they are in none of this list's numbers.
 * @param promiseDecided - A click on a line of the promises was answered
 * @param ownRows - Ratio's own open things (conversations that wait or have to be checked), shown first and without buttons; null while they are not known
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, input, output, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { KcShellHostService, KcShellRoleName, KcShellRoleNames } from '@cogiart/common/core';
import { KcItemJumpService } from '@cogiart/common/frame';
import { KcOverviewListComponent, KcOverviewRow } from '@cogiart/common/overview';
import { OpenItemsService } from '../../../../application/open-items/open-items.service';
import { FrameItemJumpService } from '../../../../application/shell/frame-item-jump.service';
import {
  OPEN_ITEM_END_KEYS,
  OPEN_ITEM_KIND_KEYS,
  OPEN_ITEM_NOT_REACHED,
  OPEN_ITEM_NOT_REACHED_SINCE_KEY,
  OPEN_ITEM_READ,
  OPEN_ITEM_READ_DONE,
  OPEN_ITEM_STATE_KEYS,
  OPEN_ITEM_UNTITLED_KEYS,
  OPEN_ITEMS_FAILED_KEY,
  OPEN_ITEMS_FIRST_ROWS,
  OpenItemDecision,
} from '../../../../domain/constants/open-items.constants';
import { AUDITUS_NOTE_PAGE, DICTOR_ORDER_PAGE } from '../../../../domain/constants/run.constants';
import { auditusNoteId, dictorOrderId } from '../../../../domain/helpers/dictor-order-url.helper';
import { isOverdue } from '../../../../domain/helpers/open-items.helper';
import { placeholderNumbers, shownText } from '../../../../domain/helpers/readable-names.helper';
import { AppPage } from '../../../../domain/models/runs/app-page.interface';
import { OpenItemSourceState } from '../../../../domain/models/open-items/open-item-source-state.interface';
import { OpenItem } from '../../../../domain/models/open-items/open-item.interface';
import { OpenItems } from '../../../../domain/models/open-items/open-items.interface';
import { formatDay } from '../../../shared/format-day.helper';
import { uiLanguage } from '../../../shared/ui-language.helper';
import { PromisedItemsComponent } from './promised-items/promised-items.component';

@Component({
  selector: 'ratio-open-items',
  imports: [TranslateModule, KcOverviewListComponent, PromisedItemsComponent],
  templateUrl: './open-items.component.html',
  styleUrl: './open-items.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OpenItemsComponent {
  private readonly service = inject(OpenItemsService);
  private readonly frameJump = inject(FrameItemJumpService);
  private readonly jumps = inject(KcShellHostService).isHosted() ? inject(KcItemJumpService) : null;
  private readonly shellJumps = this.jumps?.offered() === true;
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly ownRows = input<readonly KcOverviewRow[] | null>([]);
  readonly promiseDecided = output<void>();

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly promised = viewChild(PromisedItemsComponent);
  private turn = 0;

  protected readonly language = uiLanguage();
  protected readonly list = signal<OpenItems | null>(null);
  protected readonly failed = signal(false);
  protected readonly busy = signal(false);
  protected readonly showAll = signal(false);
  protected readonly openPromises = signal<number | null>(null);
  protected readonly failedKey = OPEN_ITEMS_FAILED_KEY;
  protected readonly kindKeys = OPEN_ITEM_KIND_KEYS;
  protected readonly endKeys = OPEN_ITEM_END_KEYS;
  protected readonly readDone = OPEN_ITEM_READ_DONE;

  protected readonly rows = computed(() => {
    const open = this.list()?.open ?? [];
    return this.showAll() ? open : open.slice(0, OPEN_ITEMS_FIRST_ROWS);
  });
  protected readonly hiddenCount = computed(() => (this.list()?.open.length ?? 0) - this.rows().length);
  protected readonly nothingOpen = computed(() => {
    const list = this.list();
    return list !== null && this.openPromises() === 0 && list.open.length === 0 && this.ownRows()?.length === 0 && list.sources.some((source) => source.state === OPEN_ITEM_READ) && !list.sources.some((source) => source.hasMore);
  });

  private readonly numbers = computed(() => {
    const list = this.list();
    const items = list === null ? [] : [...list.open, ...list.ended];
    return placeholderNumbers(items.flatMap((item) => [item.title ?? '', item.detail ?? '']));
  });

  constructor() {
    this.reload();
  }

  reload(): void {
    this.promised()?.reload();
    if (this.busy()) return;

    const turn = ++this.turn;
    this.service
      .read()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (list) => {
          if (turn === this.turn) this.show(list);
        },
        error: () => {
          if (turn === this.turn) this.failed.set(true);
        },
      });
  }

  /** The buttons of the line go away with it, so the focus moves to the heading, unless the owner is elsewhere by now. */
  protected decide(item: OpenItem, decision: OpenItemDecision): void {
    if (this.busy()) return;

    this.turn++;
    this.busy.set(true);
    this.service
      .decide(item.id, decision)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (list) => {
          this.busy.set(false);
          this.show(list);
          if (this.focusIsLost()) this.heading().nativeElement.focus({ preventScroll: true });
        },
        error: () => {
          this.busy.set(false);
          this.failed.set(true);
        },
      });
  }

  /** The entry a plain click goes to by the frame or the client shell; null where the link alone leads there. */
  protected jumpTarget(item: OpenItem): { id: string; page: AppPage; role: KcShellRoleName } | null {
    if (!this.frameJump.offered() && !this.shellJumps) return null;

    const note = item.source === 'Auditus';
    const id = note ? auditusNoteId(item.link) : dictorOrderId(item.link);
    return id === null ? null : { id, page: note ? AUDITUS_NOTE_PAGE : DICTOR_ORDER_PAGE, role: note ? KcShellRoleNames.LISTEN : KcShellRoleNames.WRITE };
  }

  /** The entry's address inside the surrounding page; null outside a frame. */
  protected framePage(target: { id: string; page: AppPage } | null): string | null {
    return target !== null && this.frameJump.offered() ? target.page.frameBase + target.page.prefix + target.id : null;
  }

  /** A modified click stays the browser's; Enter on the link arrives here as a plain click. */
  protected jump(event: MouseEvent, target: { id: string; page: AppPage; role: KcShellRoleName } | null): void {
    if (target === null || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    const gone = this.frameJump.offered() ? this.frameJump.open(target.id, target.page) : this.jumps?.jump(target.role, target.id) === true;
    if (gone) event.preventDefault();
  }

  focusHeading(): void {
    this.heading().nativeElement.focus({ preventScroll: true });
  }

  protected title(item: OpenItem): string {
    return item.title === null ? this.translate.instant(OPEN_ITEM_UNTITLED_KEYS[item.source]) : this.shown(item, item.title);
  }

  protected detail(item: OpenItem): string {
    return item.detail === null ? '' : this.shown(item, item.detail);
  }

  protected overdue(item: OpenItem): boolean {
    return isOverdue(item.dueOn, new Date());
  }

  protected day(value: string): string {
    return formatDay(value, this.language());
  }

  protected sourceKey(source: OpenItemSourceState): string {
    return source.state === OPEN_ITEM_NOT_REACHED && source.readUtc !== null ? OPEN_ITEM_NOT_REACHED_SINCE_KEY : OPEN_ITEM_STATE_KEYS[source.state];
  }

  protected sourceTime(source: OpenItemSourceState): string {
    if (source.readUtc === null) return '';
    const read = new Date(source.readUtc);
    const time: Intl.DateTimeFormatOptions = { hour: '2-digit', minute: '2-digit' };
    const today = read.toDateString() === new Date().toDateString();
    return new Intl.DateTimeFormat(this.language(), today ? time : { day: '2-digit', month: '2-digit', ...time }).format(read);
  }

  private focusIsLost(): boolean {
    const active = this.host.nativeElement.ownerDocument.activeElement;
    return active === null || active === this.host.nativeElement.ownerDocument.body || this.host.nativeElement.contains(active);
  }

  private shown(item: OpenItem, text: string): string {
    const names = item.source === 'Auditus' ? (this.list()?.names ?? undefined) : {};
    return shownText(text, names, this.numbers(), (key, params) => this.translate.instant(key, params), false);
  }

  private show(list: OpenItems): void {
    this.list.set(list);
    this.failed.set(false);
  }
}
