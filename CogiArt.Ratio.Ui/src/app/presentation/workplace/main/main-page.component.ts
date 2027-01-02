// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Main page "Ratio": the conversation with the orchestrator. The owner writes a request in the request composer (<ratio-request-composer>: what
 * the owner types or dictates is speech, anything pasted or dropped a marked block; the composer owns the draft and the segments and emits
 * them on submit; the page sends them and clears the composer once the request was accepted); the conversation marks the pasted segments of
 * the owner's messages; the run works in the background and the
 * page polls it every second while it works (only the new messages, from the run's message cursor), with a Cancel button. It shows the
 * owner's and Ratio's messages run by run, a confirmation card for every tool call that waits (app, tool, exactly the stored
 * arguments, until when; buttons Allow and Decline, the only way a waiting call runs, enabled only while the run waits; a new request
 * waits until every card is decided), the notices about missing connections or model, the notices about writing calls (may have been
 * carried out: check in the app; not run, a new confirmation is needed; refused; repeat refused; never with a retry button, kept when the
 * run stops), a warning on a card whose tool had an earlier call with an unknown outcome, and why a run stopped. Under an answered run
 * the page shows its memory part (<ratio-run-memory>): it reads the run again every second while the memory pass runs, at most
 * MEMORY_POLL_LIMIT times (longer than the pass's 60-second timeout); after that, or when a read still fails after POLL_RETRIES retries
 * (like the run poll), it says the check is late (UI-only state Late). A refused card (HTTP 409) makes the page read that run's memory part
 * again, keeping the card's error text. Cancel stays usable
 * while a confirmed call runs, so the owner can stop it; when a decision request fails, the page reads the run again, because the
 * call may have run on the server meanwhile. Model text is shown by interpolation only. "New conversation" closes the conversation on the server (a waiting
 * card is cancelled, after the owner confirmed it in a dialog; refused while a run works; New conversation and the hosted Cancel are
 * blocked for a moment after an opening from the list or the bell) and then forgets the earlier runs. A new conversation started in the chat panel is
 * heard over the channel: finished and cancelled runs leave the page, runs that work or still wait stay. A sign-out in another window
 * empties conversation, cards and composer at once, stops a running dictation and reads the session again, so the page leads to the sign-in.
 * In a plain browser this page reads the answer of its own request aloud (SpokenAnswerService); inside the client shell it has no
 * composer and never speaks. There it also hosts the spoken conversation of its composer (conversationHost): a heard sentence is
 * sent alone, the draft stays, and the page is busy until the answer is complete and handed to the voice or another window stopped
 * speaking. Leaving the page, cancel and New conversation stop the voice.
 * In the browser the composer is the one input of the app, in the shared bar dock (kc-bar-dock): it floats over every page of the
 * shell, can be moved and folded to a round button, and always sends into the current conversation, which is shown after an accepted
 * request. Folded, its microphone is locked; a run that works or a failure unfolds it. While the page is not shown only its content is
 * hidden.
 * The conversation fills the page and scrolls on its own, the input stays below it; while the owner reads near the end, new content
 * scrolls into view, otherwise the scroll position stays. Each card the owner decided leaves a one-line trace (allowed or declined, app
 * and tool) where the conversation stood when it was decided; the run API keeps no decided cards, so the page keeps these traces per run
 * until "New conversation". What an allowed call came to stays with the call notices. A small indicator shows while Ratio works (or a
 * confirmed call runs); each notice about a connection or the model has a button that opens the settings section where the owner fixes it.
 * The conversation itself (runs, polling, decisions, cancel, traces, memory) lives in RunConversationService and is shown by
 * <ratio-conversation-log>; both are shared with the chat panel.
 * Inside the client shell the shell's bar is the only input: the page shows no request composer (so nothing on it can record), says so
 * while empty, shows the working indicator, the failure and a Cancel button itself, and takes over the current conversation when the
 * bar reports an accepted run or a waiting card while the window is visible (a hidden one reads when it becomes visible).
 * A request for help with a line (HelpRequestService) shows, below the conversation, what would go out: nothing is closed or sent until
 * the owner presses Send there, and the composer and its unsent words are not touched. Send asks first about a waiting card, then
 * closes the shown conversation and starts a new run with the text as pasted and the line's id; a close that brings in a conversation
 * of the server sends nothing and keeps the preview. No heard word presses that button. Inside the client shell the run is announced to
 * the bar, so its next message continues this conversation, and this page reads nothing aloud.
 * @param runs - The runs of this conversation, oldest first
 * @param busy - True while a request or a cancel is on its way
 * @param decisions - The decision traces per run id, kept on the page because the run API returns only waiting cards
 * @param working - True while a run works in the background or a decision is on its way
 * @param errorKey - The i18n key of the last failure, or null
 * @param activityKey - The i18n key of the working indicator, or null while nothing works
 * @param visible - False while the shell shows another page (the main page stays alive, only hidden); when it turns true again, every
 * run that is not working and has cards, items or a line or collecting card in its memory part is read once, and only its memory part is replaced (no polling)
 * @param barHidden - True on a page where the house hides the bar (set by the shell): nothing is said there
 * @param restores - True where the page takes over the current conversation of the server at start and whenever the window becomes
 * visible again (set by the shell); the unsent text of the composer is not touched
 * @param openSettings - Emits the settings section a notice's button opens
 * @param readiness - What is missing before the next request; shown instead of the newest run's notices while no run works or waits
 * @param settled - Emits when a run no longer works or waits, so the readiness is read again
 * @param view - What the page shows: the list of conversations, the current conversation (default) or a finished other one. The
 * current conversation stays mounted while it is not shown, so its runs, cards and the owner's unsent words survive; showing it again
 * holds a waiting card's buttons for a moment
 * @param pastId - The finished conversation to show in the view "past"
 * @param conversationOpened - The card of a conversation the owner clicked
 * @param showCurrent - Emits after an accepted request, so the current conversation shows
 * @param changed - Emits when the runs, their status or their waiting cards change, so the list is read again
 * @param suggested - Emits when the memory may hold new suggestions, so their number is read again
 */
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { DOCUMENT } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  Injector,
  input,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { SessionStateService } from '@cogiart/common/auth';
import { KcBarDockComponent, KcBarDockContentDirective } from '@cogiart/common/bar';
import { KcShellHostService } from '@cogiart/common/core';
import { KcElsewhereService, KcPageTitleComponent } from '@cogiart/common/frame';
import { ConversationHost, ConversationTurn } from '@cogiart/common/speech';
import { ConversationsStore } from '../../../application/conversations/conversations.store';
import { TranslateModule } from '@ngx-translate/core';
import { merge } from 'rxjs';
import { OpeningHoldService } from '../../../application/conversations/opening-hold.service';
import { ConversationChannelService } from '../../../application/panel/conversation-channel.service';
import { RunConversationService } from '../../../application/runs/run-conversation.service';
import { HelpRequestService } from '../../../application/promises/help-request.service';
import { PASTED } from '../../../domain/constants/run.constants';
import { HelpPreview } from '../../../domain/models/promises/help-preview.interface';
import { OtherSpeakingService } from '../../../application/speech/other-speaking.service';
import { SpokenAnswerService } from '../../../application/speech/spoken-answer.service';
import { HEARD_SEGMENT_KIND } from '../../../domain/constants/heard.constants';
import { withoutSaidAtTheAnswer } from '../../../domain/helpers/said-at-the-answer.helper';
import { PAGE_VISIBLE } from '../../../domain/constants/bar-page.constants';
import { PANEL_EMPTY_KEY } from '../../../domain/constants/panel.constants';
import { CHAT_EMPTY_KEY, CHAT_TITLE_KEY } from '../../../domain/constants/run.constants';
import { SettingsSection } from '../../../domain/constants/settings-sections.constants';
import { RequestSegment } from '../../../domain/models/runs/request-segment.interface';
import { RunView } from '../../../domain/models/runs/run-view.interface';
import { ConnectionNoticesComponent } from '../../shared/connection-notices/connection-notices.component';
import { ConversationLogComponent } from '../../shared/conversation-log/conversation-log.component';
import { NewConversationQuestionService } from '../../shared/new-conversation-question.service';
import { RequestComposerComponent } from '../../shared/request-composer/request-composer.component';
import { HelpPreviewComponent } from './help-preview/help-preview.component';
import { ConversationListComponent } from '../conversations/conversation-list/conversation-list.component';
import { PastConversationComponent } from '../conversations/past-conversation/past-conversation.component';
import { ConversationView, CURRENT_CONVERSATION } from '../../../domain/constants/conversation.constants';
import { ConversationOverview } from '../../../domain/models/conversations/conversation-overview.interface';
import { ConnectionNotice } from '../../../domain/models/runs/connection-notice.interface';

@Component({
  selector: 'ratio-main-page',
  imports: [
    TranslateModule,
    KcPageTitleComponent,
    ConnectionNoticesComponent,
    ConversationLogComponent,
    RequestComposerComponent,
    KcBarDockComponent,
    KcBarDockContentDirective,
    ConversationListComponent,
    PastConversationComponent,
    HelpPreviewComponent,
  ],
  providers: [RunConversationService, SpokenAnswerService],
  templateUrl: './main-page.component.html',
  styleUrl: './main-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:visibilitychange)': 'onVisibilityChange()' },
})
export class MainPageComponent {
  private readonly conversation = inject(RunConversationService);
  private readonly spoken = inject(SpokenAnswerService);
  private readonly composer = viewChild(RequestComposerComponent);
  private readonly dock = viewChild(KcBarDockComponent);
  private readonly log = viewChild.required(ConversationLogComponent);
  private readonly channel = inject(ConversationChannelService);
  private readonly document = inject(DOCUMENT);
  private readonly session = inject(SessionStateService);
  private readonly question = inject(NewConversationQuestionService);
  private readonly injector = inject(Injector);
  private readonly list = inject(ConversationsStore);
  private wasHidden = false;
  private readonly otherSpeaking = inject(OtherSpeakingService);
  private stopAsked = false;
  protected readonly help = inject(HelpRequestService);
  private readonly chat = viewChild.required<ElementRef<HTMLElement>>('chat');
  private readonly conversationArea = viewChild.required<ElementRef<HTMLElement>>('conversationArea');
  private askingForHelp = false;
  /** True from the press of Send until its run was accepted or it came to nothing: Cancel is locked meanwhile. */
  readonly sendingHelp = signal(false);

  readonly visible = input(true);
  readonly barHidden = input(false);
  readonly restores = input(false);
  readonly readiness = input<readonly ConnectionNotice[] | null>(null);
  readonly settled = output<void>();
  readonly openSettings = output<SettingsSection>();
  readonly view = input<ConversationView>('current');
  readonly pastId = input(CURRENT_CONVERSATION);
  readonly conversationOpened = output<ConversationOverview>();
  readonly showCurrent = output<void>();
  readonly changed = output<void>();
  readonly suggested = output<void>();

  readonly hosted = inject(KcShellHostService).isHosted;
  readonly emptyKey = CHAT_EMPTY_KEY;
  readonly hostedEmptyKey = PANEL_EMPTY_KEY;

  readonly runs = this.conversation.runs;
  readonly busy = this.conversation.busy;
  readonly openingHeld = inject(OpeningHoldService).held;
  readonly decisions = this.conversation.decisions;
  readonly errorKey = this.conversation.errorKey;
  readonly titleKey = CHAT_TITLE_KEY;
  readonly waiting = this.conversation.waiting;
  readonly working = this.conversation.working;
  readonly activityKey = this.conversation.activityKey;
  readonly notices = computed<readonly ConnectionNotice[]>(() =>
    this.working() || this.waiting() ? this.conversation.notices() : (this.readiness() ?? this.conversation.notices()),
  );
  readonly answerNotices = computed(() => withoutSaidAtTheAnswer(this.notices(), this.runs().at(-1)));
  private readonly barDrawnOutside = inject(KC_FRAME_OUTSIDE, { optional: true })?.bar !== undefined;
  private wasBusy = false;
  readonly helpBlocked = computed(() => this.busy() || this.openingHeld() || this.conversation.restoring() || this.working());
  readonly conversationHost: ConversationHost = {
    busy: computed(() => this.busy() || this.working() || (this.spoken.owed() && !this.waiting()) || this.otherSpeaking.active()),
    cardOpen: this.waiting,
    send: (turn) => this.sendHeard(turn),
    stopRun: () => this.stopHeard(),
  };

  constructor() {
    this.channel.cleared.pipe(takeUntilDestroyed()).subscribe(() => this.conversation.forgetClosed());
    // Closing and sending keep the page busy without a gap; once it is free again the send is over, whatever came of it.
    effect(() => {
      if (!this.busy()) untracked(() => this.sendingHelp.set(false));
    });
    // The page ends with the signed-in shell, and what the owner was about to send ends with it.
    inject(DestroyRef).onDestroy(() => this.help.clear());
    this.channel.signedOut.pipe(takeUntilDestroyed()).subscribe(() => {
      this.conversation.reset();
      this.help.clear();
      this.composer()?.speech.cancel();
      this.composer()?.clear();
      this.composer()?.endConversation();
      this.session.load().subscribe();
    });
    // Inside the client shell the next send comes from the bar, which does not pass through this page.
    this.channel.accepted.pipe(takeUntilDestroyed()).subscribe(() => this.help.forgetGone());
    merge(this.channel.accepted, this.channel.cardWaiting)
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.takeFromBar());
    effect(() => {
      if (this.restores()) untracked(() => this.conversation.restore());
    });
    effect(() => {
      const visible = this.visible();
      const returned = visible && this.wasHidden;
      this.wasHidden = !visible;
      if (!visible) untracked(() => this.spoken.leave());
      if (returned) {
        untracked(() => this.conversation.reloadShownMemory());
      }
    });
    // Going from one other page to the next leaves visible as it is, so the page without a bar is told on its own.
    effect(() => {
      if (this.barHidden()) untracked(() => this.spoken.leave());
    });
    effect(() => {
      const busy = this.working() || this.waiting();
      const ended = this.wasBusy && !busy;
      this.wasBusy = busy;
      if (ended) untracked(() => this.settled.emit());
    });
    effect(() => {
      const dock = this.dock();
      if (this.working() || this.errorKey()) untracked(() => dock?.expand());
    });
    if (inject(KcElsewhereService).inFrame) this.followList();
    effect(() => {
      if (this.conversation.memoryRevision() > 0) untracked(() => this.suggested.emit());
    });
    let shown = '';
    effect(() => {
      const state = this.runs()
        .map((run) => `${run.id}:${run.status}:${run.pending.length}`)
        .join();
      if (state === shown) return;
      shown = state;
      untracked(() => this.changed.emit());
    });
    let previous: ConversationView | null = null;
    effect(() => {
      const view = this.view();
      const entered = view === 'current' && previous !== null && previous !== 'current';
      previous = view;
      if (view !== 'current') untracked(() => this.spoken.leave());
      if (entered) untracked(() => this.enterConversation());
    });
  }

  /** Inside a frame the bar and the chat window are heard over the list of the server: it changed, so the conversation is read again. */
  private followList(): void {
    let known: string | null = null;
    effect(() => {
      if (!this.list.loaded()) return;
      const state = this.list
        .conversations()
        .map((item) => `${item.id}:${item.current}:${item.status}:${item.runIds.join()}`)
        .join(';');
      const changed = known !== null && known !== state;
      known = state;
      if (changed) untracked(() => this.restores() && this.conversation.restore());
    });
  }

  private enterConversation(): void {
    if (this.conversation.waiting()) this.conversation.holdCards();
    if (this.restores()) this.conversation.restore();
  }

  onVisibilityChange(): void {
    if (this.restores() && this.document.visibilityState === PAGE_VISIBLE) {
      this.conversation.restore();
    }
  }

  send(segments: RequestSegment[]): void {
    if (this.composer()?.holdSendForRecording()) return;
    this.deliver(segments, () => this.composer()?.clear());
  }

  sendHelp(preview: HelpPreview): void {
    if (this.helpBlocked() || this.askingForHelp) return;
    if (!this.waiting()) {
      this.closeForHelp(preview);
      return;
    }

    this.askingForHelp = true;
    void this.question.ask(this.injector).then((discard) => {
      this.askingForHelp = false;
      if (discard) this.closeForHelp(preview);
    });
  }

  cancelHelp(): void {
    if (this.sendingHelp()) return;
    this.help.clear();
    this.focusConversation();
  }

  /** Only a close that leaves no conversation behind goes on to send; one that finds a conversation shows it and keeps the preview. */
  private closeForHelp(preview: HelpPreview): void {
    if (this.help.preview() !== preview || this.helpBlocked()) return;
    this.spoken.silenceByPerson();
    this.sendingHelp.set(true);
    this.conversation.close([], () => {
      this.log().follow();
      this.channel.announceCleared();
      if (this.help.preview() !== preview) return;
      this.deliver(
        [{ kind: PASTED, text: preview.text }],
        (run) => {
          this.help.sent(preview, run.helpDropped === true);
          this.focusConversation();
        },
        preview.promiseId,
      );
    });
  }

  /** Takes the focus where an element above the page went away; not the field, which would open the keyboard of a phone. */
  focusChat(): void {
    this.chat().nativeElement.focus({ preventScroll: true });
  }

  private focusConversation(): void {
    this.conversationArea().nativeElement.focus();
  }

  private sendHeard(turn: ConversationTurn): boolean {
    if (this.busy() || this.working() || this.waiting()) return false;
    this.deliver([{ kind: HEARD_SEGMENT_KIND, text: turn.text }]);
    return true;
  }

  private deliver(segments: RequestSegment[], accepted?: (run: RunView) => void, helpWithPromiseId?: string): void {
    const continued = this.runs().at(-1)?.id ?? null;
    // Inside the client shell this page never speaks.
    const speaks = !this.hosted();
    this.stopAsked = false;
    this.help.forgetGone();
    this.log().follow();
    if (speaks) this.spoken.prepare();
    // The last words of a spoken conversation can be sent when the page has left already.
    if (this.barHidden()) this.spoken.leave();
    this.conversation.send(
      segments,
      (run) => {
        accepted?.(run);
        // The request still counts as on its way inside this callback, and a cancel is refused until it is over.
        if (this.stopAsked) queueMicrotask(() => this.conversation.cancel());
        else if (speaks) this.spoken.follow(run.id);
        // Another window can continue or show this conversation (the client's bar and chat window, or a frame that draws the bar):
        // it hears of the run from here.
        if (this.barDrawnOutside || this.hosted()) this.channel.announceAccepted(run.id, continued);
        if (this.view() !== 'current') this.showCurrent.emit();
      },
      () => this.spoken.refused(),
      helpWithPromiseId,
    );
  }

  private stopHeard(): void {
    this.spoken.silenceByPerson();
    if (this.busy()) this.stopAsked = true;
    else if (this.working()) this.conversation.cancel();
  }

  cancel(): void {
    if (this.openingHeld()) return;
    this.spoken.silenceByPerson();
    this.conversation.cancel();
  }

  /** A deleted conversation leaves this page and the other windows at once. */
  forget(conversationId: string): void {
    if (!this.runs().some((run) => run.id === conversationId)) return;
    this.spoken.silenceByPerson();
    this.conversation.reset();
    this.channel.announceCleared();
  }

  private takeFromBar(): void {
    if (!this.hosted() || this.document.visibilityState !== PAGE_VISIBLE) return;
    this.conversation.touch();
    this.conversation.restore();
  }

  startOver(): void {
    if (this.openingHeld()) return;
    if (!this.waiting()) {
      this.closeConversation();
      return;
    }
    void this.question.ask(this.injector).then((discard) => {
      if (discard) this.closeConversation();
    });
  }

  private closeConversation(): void {
    this.spoken.silenceByPerson();
    this.conversation.close([], () => {
      this.log().follow();
      this.channel.announceCleared();
    });
  }
}
