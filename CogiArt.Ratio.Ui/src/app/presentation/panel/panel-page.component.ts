// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The chat panel /panel: the window the client shell docks to the input bar. It shows the conversation the bar writes (messages,
 * Allow and Decline cards, call notices, memory part, as on the main page) inside the shared panel frame of CogiArt.Common
 * (kc-panel-frame, role conduct), whose head holds cancel, new conversation and, hosted, the close cross; it has no composer or navigation.
 * While one conversation is only looked at, the way back to the current one is the only command of the app in the head. In a chat
 * window that draws card and head itself the frame reports these commands there instead. It hears accepted runs from the bar (ids only) and reads the run named by the
 * query parameter order when it starts. It takes over the current conversation of the server when it starts and whenever it becomes
 * visible (at start the run of the address wins over another one, and it is never dropped by a later read; when the server no longer knows it,
 * the current conversation is taken instead). When the bar says a request was refused because a card waits, it takes the current
 * conversation, which is the waiting one. A sign-out in another window empties the panel at once. New conversation closes it on the server first (after a dialog while a card waits) and is not offered while a run is being read. While no run works or waits, the hints about connections are read anew (when a shown
 * run has some, when the window becomes visible and every few seconds while a hint stands), so a hint that is no longer true goes. A card runs only by the owner's click on it: nothing here focuses a control or decides by key.
 * Inside the client shell it has no guard, shows the session state itself (the conversation is only hidden), never leaves /panel
 * (notices have no settings button) and closes by the cross or Escape (not while a dialog is open) through ShellSignalService. In a plain browser it needs a
 * signed-in owner and the notices lead to the settings.
 *
 * What the client shell could not do (a jump to a draft that failed; the panel has no toast) stands as an alert above the conversation
 * until the owner dismisses it, closes the panel or starts a new conversation; its appearing and going hold a waiting card's buttons.
 *
 * In the chat window of a frame it also offers the cross and closes by Escape; the settings a notice leads to open in the frame's
 * main window.
 * @param order - The id of a run to show at start; anything that is no id is ignored
 * @param look - In the chat window of a frame: the id of a conversation to show only to read. The current conversation stays as it is
 *   and comes back by the button above it or with the next request from the bar; anything that is no id is ignored
 */
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, ElementRef, inject, Injector, input, OnInit, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { SessionStateService } from '@cogiart/common/auth';
import { KcBarRole, KcPanelFrameComponent } from '@cogiart/common/bar';
import { KC_FRAME_OUTSIDE, KcFramePanelAction } from '@cogiart/common/frame/outside';
import { KcShellHostService, KcShellNoticeService } from '@cogiart/common/core';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { ConversationsStore } from '../../application/conversations/conversations.store';
import { ConversationChannelService } from '../../application/panel/conversation-channel.service';
import { PanelRunIntakeService } from '../../application/panel/panel-run-intake.service';
import { recheckWhile } from '../../application/runs/recheck-while.helper';
import { ReadinessService } from '../../application/runs/readiness.service';
import { RunConversationService } from '../../application/runs/run-conversation.service';
import { pageAccess } from '../../application/session/page-access.helper';
import { ShellSignalService } from '../../application/shell/shell-signal.service';
import { withoutSaidAtTheAnswer } from '../../domain/helpers/said-at-the-answer.helper';
import { SETTINGS_SECTION_PARAMETER, SETTINGS_URL } from '../../domain/constants/app-paths.constants';
import { BAR_ACCESS_TEXT_KEYS, BarAccessState, PAGE_VISIBLE } from '../../domain/constants/bar-page.constants';
import { PANEL_EMPTY_KEY, PANEL_EXPIRED_KEY, PANEL_PAGE_CLASS, RUN_ID_PATTERN } from '../../domain/constants/panel.constants';
import { SettingsSection } from '../../domain/constants/settings-sections.constants';
import { ConnectionNotice } from '../../domain/models/runs/connection-notice.interface';
import { ConnectionNoticesComponent } from '../shared/connection-notices/connection-notices.component';
import { ConversationLogComponent } from '../shared/conversation-log/conversation-log.component';
import { PastConversationComponent } from '../workplace/conversations/past-conversation/past-conversation.component';
import { NewConversationQuestionService } from '../shared/new-conversation-question.service';
import { uiLanguage } from '../shared/ui-language.helper';
import { PANEL_BACK_ACTION, PANEL_BACK_KEY, PANEL_CANCEL_ACTION, PANEL_CANCEL_KEY } from './panel-page.constants';

@Component({
  selector: 'ratio-panel-page',
  imports: [TranslateModule, KcPanelFrameComponent, ConnectionNoticesComponent, ConversationLogComponent, PastConversationComponent],
  providers: [RunConversationService, PanelRunIntakeService],
  templateUrl: './panel-page.component.html',
  styleUrl: './panel-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(window:focus)': 'recheckSession()',
    '(document:visibilitychange)': 'onVisibilityChange()',
    '(document:keydown.escape)': 'onEscape($event)',
  },
})
export class PanelPageComponent implements OnInit {
  private readonly session = inject(SessionStateService);
  private readonly shell = inject(ShellSignalService);
  private readonly channel = inject(ConversationChannelService);
  private readonly intake = inject(PanelRunIntakeService);
  private readonly router = inject(Router);
  private readonly document = inject(DOCUMENT);
  private readonly question = inject(NewConversationQuestionService);
  private readonly injector = inject(Injector);
  private readonly modals = inject(NgbModal);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  protected readonly role = KcBarRole.CONDUCT;
  private readonly translate = inject(TranslateService);
  private readonly language = uiLanguage();
  readonly conversation = inject(RunConversationService);
  private readonly notices = inject(KcShellNoticeService);
  readonly shellNotice = this.notices.text.asReadonly();
  readonly hosted = inject(KcShellHostService).isHosted;
  private readonly chat = inject(KC_FRAME_OUTSIDE, { optional: true })?.chat;
  readonly closable = computed(() => this.hosted() || this.chat !== undefined);
  /** In the client only a frame's chat window can have a settings page opened. */
  readonly linkable = computed(() => !this.hosted() || this.chat !== undefined);

  readonly order = input<string>();
  readonly look = input<string>();
  private readonly conversations = inject(ConversationsStore);
  /** The conversation only looked at; null shows the current one, also when the asked-for one is the current one. */
  readonly viewed = computed(() => {
    const id = this.look();
    if (this.chat === undefined || id === undefined || !RUN_ID_PATTERN.test(id) || this.blockedTextKey() !== null) return null;
    return this.conversations.conversations().some((entry) => entry.id === id && entry.current) ? null : id;
  });
  readonly access = pageAccess(this.session, this.hosted);
  readonly blockedTextKey = computed(() => {
    const access = this.access();
    return access === BarAccessState.READY ? null : BAR_ACCESS_TEXT_KEYS[access];
  });
  readonly offersRetry = computed(() => this.access() === BarAccessState.UNREACHABLE);
  readonly reading = computed(() => this.intake.reading() || this.conversation.restoring());
  readonly cancellable = computed(() => this.conversation.working() || this.conversation.waiting());
  readonly emptyKey = computed(() => (this.intake.expired() ? PANEL_EXPIRED_KEY : PANEL_EMPTY_KEY));
  readonly headActions = computed<readonly KcFramePanelAction[]>(() => {
    this.language();
    if (this.viewed() !== null) return [{ key: PANEL_BACK_ACTION, label: this.translate.instant(PANEL_BACK_KEY), icon: PANEL_BACK_ACTION }];
    if (!this.cancellable() || this.blockedTextKey() !== null) return [];
    return [{ key: PANEL_CANCEL_ACTION, label: this.translate.instant(PANEL_CANCEL_KEY), icon: PANEL_CANCEL_ACTION, disabled: this.conversation.busy() }];
  });
  private readonly readiness = inject(ReadinessService);
  private readonly current = signal<readonly ConnectionNotice[] | null>(null);
  private readonly idle = computed(() => !this.conversation.working() && !this.conversation.waiting());
  readonly connectionNotices = computed(() =>
    withoutSaidAtTheAnswer(this.idle() ? (this.current() ?? this.conversation.notices()) : this.conversation.notices(), this.conversation.runs().at(-1)),
  );
  private anchor: string | null = null;
  private ordered: string | null = null;

  constructor() {
    const root = this.document.documentElement;
    root.classList.add(PANEL_PAGE_CLASS);
    inject(DestroyRef).onDestroy(() => root.classList.remove(PANEL_PAGE_CLASS));
    effect(() => {
      if (this.look() !== undefined && this.chat && this.access() === BarAccessState.READY) untracked(() => this.conversations.load());
    });
    this.channel.accepted.pipe(takeUntilDestroyed()).subscribe((run) => {
      this.backToCurrent();
      this.intake.accept(run);
      this.conversation.pageForBar(run.runId);
      this.recheckSession();
    });
    this.channel.cardWaiting.pipe(takeUntilDestroyed()).subscribe(() => {
      this.backToCurrent();
      this.showWaitingRun();
    });
    this.channel.signedOut.pipe(takeUntilDestroyed()).subscribe(() => this.signedOut());
    this.intake.missing.pipe(takeUntilDestroyed()).subscribe((runId) => this.dropAddressedRun(runId));
    effect(() => {
      this.shellNotice();
      untracked(() => {
        if (this.conversation.waiting()) this.conversation.holdCards();
      });
    });
    effect(() => {
      const stored = this.conversation.notices();
      const idle = this.idle();
      untracked(() => {
        this.current.set(null);
        if (idle && stored.length > 0) this.readNotices();
      });
    });
    recheckWhile(
      computed(() => this.access() === BarAccessState.READY && this.idle() && this.conversation.notices().length > 0 && this.current()?.length !== 0),
      () => this.recheckNotices(),
    );
    effect(() => {
      if (this.access() !== BarAccessState.READY) return;
      untracked(() => {
        this.intake.resume();
        this.takeCurrent();
      });
    });
  }

  ngOnInit(): void {
    this.recheckSession();
    const order = this.order();
    if (order === undefined || !RUN_ID_PATTERN.test(order)) return;
    this.anchor = order;
    this.ordered = order;
    this.intake.accept({ runId: order, continuedRunId: null });
  }

  recheckSession(): void {
    if (!this.hosted()) {
      this.intake.resume();
      return;
    }
    this.session.load().subscribe(() => {
      if (this.access() === BarAccessState.READY) this.intake.resume();
    });
  }

  onVisibilityChange(): void {
    if (this.document.visibilityState !== PAGE_VISIBLE) return;
    this.recheckSession();
    this.conversation.reloadShownMemory();
    if (this.idle() && this.conversation.notices().length > 0) this.readNotices();
    if (this.access() === BarAccessState.READY) this.takeCurrent();
  }

  onEscape(event: Event): void {
    const key = event as KeyboardEvent;
    if (!this.closable() || key.repeat || key.isComposing || this.modals.hasOpenModals()) return;
    if (key.target instanceof Node && this.host.querySelector('kc-panel-frame')?.contains(key.target)) return;
    this.close();
  }

  onHeadAction(key: string): void {
    if (key === PANEL_BACK_ACTION) this.backToCurrent();
    else if (key === PANEL_CANCEL_ACTION) this.conversation.cancel();
  }

  backToCurrent(): void {
    if (this.look() !== undefined) void this.router.navigate([], { queryParams: { look: null }, queryParamsHandling: 'merge' });
  }

  dismissShellNotice(): void {
    this.notices.text.set(null);
  }

  close(): void {
    this.dismissShellNotice();
    (this.document.activeElement as HTMLElement | null)?.blur();
    this.channel.announceClosed();
    if (this.chat) this.chat.close();
    else this.shell.closePanel();
  }

  startOver(): void {
    if (this.reading()) return;
    if (!this.conversation.waiting()) {
      this.closeConversation();
      return;
    }
    void this.question.ask(this.injector).then((discard) => {
      if (discard && !this.reading()) this.closeConversation();
    });
  }

  private closeConversation(): void {
    this.dismissShellNotice();
    this.conversation.close(this.intake.pendingIds(), (closed) => {
      this.intake.forget(closed);
      this.channel.announceCleared();
    });
  }

  private signedOut(): void {
    this.anchor = null;
    this.ordered = null;
    this.intake.reset();
    this.conversation.reset();
    this.conversations.reset();
    this.backToCurrent();
    this.session.load().subscribe();
  }

  private showWaitingRun(): void {
    this.anchor = null;
    this.conversation.touch();
    this.recheckSession();
    if (this.access() === BarAccessState.READY) this.takeCurrent();
  }

  private dropAddressedRun(runId: string): void {
    if (runId !== this.ordered) return;
    this.anchor = null;
    this.ordered = null;
    this.conversation.touch();
    if (this.access() === BarAccessState.READY) this.takeCurrent();
  }

  /** A run keeps the notices of its own time; what the owner changed since is only known to a new read. */
  private readNotices(): void {
    this.readiness.read().subscribe((notices) => this.current.set(notices));
  }

  /** A read that fails, for example while the server restarts, changes nothing: the next one tells. */
  private recheckNotices(): void {
    this.readiness.read(true).subscribe((notices) => {
      if (notices !== null) this.current.set(notices);
    });
  }

  private takeCurrent(): void {
    this.conversation.restore(this.anchor, () => (this.anchor = null), this.ordered);
  }

  openSettings(section: SettingsSection): void {
    if (this.chat) {
      this.chat.open('settings', section);
      return;
    }
    void this.router.navigate([SETTINGS_URL], { queryParams: { [SETTINGS_SECTION_PARAMETER]: section } });
  }
}
