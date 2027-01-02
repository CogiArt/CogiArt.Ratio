// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The bar page /bar: the Ratio bar alone (the request composer with the brain role icon and stripe, the microphone and the send button)
 * without header, footer, navigation or conversation, for the client shell that frames it. The owner writes or dictates a request and
 * sends it; the page starts the run through RunsService exactly like the main page does (the segments the composer emits, no earlier
 * run to continue in a plain browser), clears the composer once the request was accepted and shows one confirmation line. The page keeps no conversation; it
 * reads the run it sent (every second, more often at the start in the conversation mode) only while spoken replies are on, to say the answer. It owns its own composer, so the draft of the main page is never touched. The page background is transparent (class
 * on the html element while the page lives) and the field has the focus when the page opens and after each send.
 * In a plain browser the confirmation links to the main page, where the run appears in the conversation. Inside the client shell
 * (KcShellHostService) the page reports ready at once, the composer shows grip, fold, settings and conversation toggle, each sent to
 * the shell through ShellSignalService and an accepted run is signalled with its id. The route has no guard there: while there is no session the access frame shows the state (the composer
 * is only hidden and its microphone locked, so the draft survives and nothing records), and the session is checked again when the window
 * gets the focus or becomes visible. The client's bar has a session of its own: without one it asks the client silently for one
 * (kcBarSignIn; again on focus and when shown), tells the panel about a success, and its button signs in visibly; it also ends
 * its session when the whole client signs out. The shell's window is one bar high, so hosted nothing is added below the bar (no confirmation
 * line; the panel shows the run) and the composer shows its status as one line.
 * The shell of contract 2 only hides a folded bar and never loads it anew (keepsOnFold): text, run to continue and the answer toggle
 * stay (the shell opens the panel again with the bar, so fold resets nothing), a running recording ends because the window is hidden
 * (CogiArt.Common), and when the bar is shown again it checks the session, takes the current conversation, drops the hint of a
 * waiting card (it may be decided by now; a send says it again) and puts the focus back into the field. A new conversation is
 * started in the panel, which the conversation toggle shows.
 * Only there a request continues the conversation of the last accepted one: the accepted run is announced to the chat panel
 * (ConversationChannelService, ids only). The conversation is forgotten when the panel starts a new one or the server no longer knows
 * it (404, the text stays); Escape and a closed panel count the answer as not shown. Hosted, the run to continue is taken from the
 * server's current conversation when the bar can take requests, when it becomes visible and after a new conversation started while a
 * request was on its way, so a reload keeps the conversation and bar and panel agree. A run the main window announces is continued too. A request refused because a card waits keeps the
 * text and says so; hosted, the bar then has the shell show the panel with the waiting run (never a toggle, which could hide it) and
 * continues that run. The hint goes when panel or main page say the card no longer waits, when a new conversation starts and
 * when the bar is shown again. A sign-out in another window empties the composer at once, stops a recording, forgets the conversation and
 * drops a request on its way. A key still held from another window sends nothing (the library's field and the composer see to it).
 * The bar is the window that reads the answer of its own request aloud (SpokenAnswerService) when spoken replies are on; Escape,
 * fold, the role icon, a hidden answer, a hand-over and anything that ends the session stop it. After fold, the role icon and a hidden
 * answer the run is followed on, so a later official warning is marked.
 * Hosted, the bar also hosts the spoken conversation of its composer (conversationHost): a heard sentence is sent alone, the draft
 * stays, and while the mode is on the page follows the run of the conversation (ConversationRunWatchService) to know when it works
 * and when a card waits. A plain browser's /bar offers no conversation.
 * Hosted in a shell of contract 2 the bar also hands text over to the other apps' bars and takes theirs (BarHandOverService).
 * @param busy - True while the start request is on its way
 * @param errorKey - The i18n key of the last failure, or null
 * @param started - True after a request was accepted, until the next send
 * @param answerShown - What the bar last asked the shell for: the answer is shown
 * @param access - Whether the bar can take a request, else why not; always ready in a plain browser
 */
import { effect, ChangeDetectionStrategy, Component, DestroyRef, OnInit, afterNextRender, afterRenderEffect, computed, inject, Injector, signal, untracked, viewChild } from '@angular/core';
import { DOCUMENT } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { merge, takeUntil } from 'rxjs';
import { RouterLink } from '@angular/router';
import { DataAuthService, kcBarSignIn, SessionStateService } from '@cogiart/common/auth';
import { KcShellHostService } from '@cogiart/common/core';
import { ConversationHost, ConversationTurn } from '@cogiart/common/speech';
import { TranslateModule } from '@ngx-translate/core';
import { ConversationChannelService } from '../../application/panel/conversation-channel.service';
import { retryTransient } from '../../application/runs/retry-transient.helper';
import { ConversationRunWatchService } from '../../application/runs/conversation-run-watch.service';
import { runErrorKey, waitingRunIdOf } from '../../application/runs/run-error-key.helper';
import { PageShowService } from '../../application/shell/page-show.service';
import { PAGE_SHOW_KEYS } from '../../domain/constants/page-show.constants';
import { WishedPage } from '../../domain/models/panel/wished-page.interface';
import { RunsService } from '../../application/runs/runs.service';
import { OtherSpeakingService } from '../../application/speech/other-speaking.service';
import { SpokenAnswerService } from '../../application/speech/spoken-answer.service';
import { pageAccess } from '../../application/session/page-access.helper';
import { ShellSignalService } from '../../application/shell/shell-signal.service';
import { provideBarSpeechSettingsOpener } from '../../application/speech/provide-bar-speech-settings-opener';
import { RATIO_URL } from '../../domain/constants/app-paths.constants';
import { BAR_PAGE_CLASS, BarAccessState, PAGE_VISIBLE } from '../../domain/constants/bar-page.constants';
import { HEARD_SEGMENT_KIND } from '../../domain/constants/heard.constants';
import { AWAITING_CONFIRMATION, ERROR_CARD_WAITING_KEY, HTTP_NOT_FOUND, WORKING_KEY } from '../../domain/constants/run.constants';
import { RequestSegment } from '../../domain/models/runs/request-segment.interface';
import { RequestComposerComponent } from '../shared/request-composer/request-composer.component';
import { BarHandOverService } from './bar-hand-over.service';
import { BarAccessFrameComponent } from './bar-access-frame/bar-access-frame.component';

const SIGNED_IN = 'SignedIn';
const SIGNED_OUT = 'SignedOut';
const CONVERSATION_EXPIRED_KEY = 'ratio.bar.expired';

@Component({
  selector: 'ratio-bar-page',
  imports: [TranslateModule, RouterLink, RequestComposerComponent, BarAccessFrameComponent],
  providers: [provideBarSpeechSettingsOpener(), BarHandOverService, SpokenAnswerService, ConversationRunWatchService],
  templateUrl: './bar-page.component.html',
  styleUrl: './bar-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(window:focus)': 'onFocus()',
    '(document:visibilitychange)': 'onVisibilityChange()',
  },
})
export class BarPageComponent implements OnInit {
  private readonly service = inject(RunsService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly composer = viewChild.required(RequestComposerComponent);
  private readonly session = inject(SessionStateService);
  private readonly document = inject(DOCUMENT);
  private readonly auth = inject(DataAuthService);
  private readonly channel = inject(ConversationChannelService);
  private readonly spoken = inject(SpokenAnswerService);
  private readonly watch = inject(ConversationRunWatchService);
  private readonly otherSpeaking = inject(OtherSpeakingService);
  private readonly pages = inject(PageShowService);
  private readonly startedRun = signal<{ readonly id: string; readonly heard: boolean } | null>(null);
  private talking = false;
  private stopAsked = false;
  private lastRunId: string | null = null;
  private conversation = 0;
  private sends = 0;
  readonly shell = inject(ShellSignalService);
  readonly handOver = inject(BarHandOverService);
  readonly hosted = inject(KcShellHostService).isHosted;
  private readonly barSignIn = kcBarSignIn({
    signedOut: () => this.hosted() && this.session.state()?.state === SIGNED_OUT,
    ownSignIn: () => this.shell.login(),
    signedIn: () => {
      this.channel.announceSignedIn();
      this.session.load().subscribe();
    },
    signOut: {
      endSession: () => this.auth.signOut(),
      showSignedOut: (elsewhere) => {
        if (elsewhere) this.channel.signedOutElsewhere();
        else this.channel.announceSignedOut();
        this.signedOut();
      },
    },
  });

  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly started = signal(false);
  readonly activityKey = computed(() => (this.busy() ? WORKING_KEY : null));
  readonly ratioUrl = RATIO_URL;
  readonly answerShown = signal(false);
  readonly access = pageAccess(this.session, this.hosted);
  readonly takesRequests = computed(() => this.access() === BarAccessState.READY);
  readonly blockedState = computed(() => {
    const access = this.access();
    return access === BarAccessState.READY ? null : access;
  });

  readonly conversationHost: ConversationHost | null = this.hosted()
    ? {
        busy: computed(
          () =>
            this.busy() ||
            this.handOver.pending() ||
            this.watch.working() ||
            (this.spoken.owed() && !this.watch.cardOpen()) ||
            this.otherSpeaking.active(),
        ),
        cardOpen: this.watch.cardOpen,
        send: (turn) => this.sendHeard(turn),
        stopRun: () => this.stopHeard(),
      }
    : null;

  constructor() {
    const root = this.document.documentElement;
    root.classList.add(BAR_PAGE_CLASS);
    this.destroyRef.onDestroy(() => root.classList.remove(BAR_PAGE_CLASS));
    effect(() => {
      const id = this.startedRun()?.id;
      const note = id === undefined ? null : this.pages.note(id);
      if (note !== null) untracked(() => this.sayStayed(note));
    });
    this.channel.cleared.pipe(takeUntilDestroyed()).subscribe(() => this.forgetConversation());
    this.channel.accepted.pipe(takeUntilDestroyed()).subscribe(({ runId }) => this.continueRun(runId));
    this.channel.pageWished.pipe(takeUntilDestroyed()).subscribe((wished) => this.showWished(wished));
    this.channel.closed.pipe(takeUntilDestroyed()).subscribe(() => this.answerShown.set(false));
    this.channel.signedOut.pipe(takeUntilDestroyed()).subscribe(() => this.signedOut());
    merge(this.channel.cardSettled, this.channel.cleared)
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.dropCardHint());
    afterNextRender(() => this.composer().focus());
    this.handOver.connect({ composer: this.composer, busy: this.busy, errorKey: this.errorKey, access: this.access });
    afterRenderEffect(() => {
      const ready = this.takesRequests();
      if (this.hosted()) untracked(() => this.followAccess(ready));
    });
  }

  ngOnInit(): void {
    this.shell.ready();
    if (this.hosted()) this.handOver.listen();
    this.recheckSession();
  }

  recheckSession(): void {
    if (!this.hosted()) return;
    this.refreshSpeech();
    this.session.load().subscribe();
  }

  onFocus(): void {
    if (!this.hosted()) return;
    this.refreshSpeech();
    this.session.load().subscribe(() => this.barSignIn.retry());
  }

  requestSignIn(): void {
    if (this.access() === BarAccessState.SIGNED_OUT) this.barSignIn.signIn();
    else this.shell.login();
  }

  onVisibilityChange(): void {
    if (this.document.visibilityState !== PAGE_VISIBLE) return;
    this.onFocus();
    this.takeCurrent();
    this.shownAgain();
  }

  onEscape(): void {
    this.spoken.silenceByPerson();
    this.answerShown.set(false);
    this.shell.escape();
  }

  fold(): void {
    this.spoken.leave();
    this.shell.close();
  }

  pressRoleIcon(): void {
    this.spoken.leave();
    this.handOver.pressRoleIcon();
  }

  toggleAnswer(): void {
    this.answerShown.update((shown) => !shown);
    if (!this.answerShown()) this.spoken.leave();
    this.shell.toggleAnswer();
  }

  /**
   * Temporary order, until CogiArt.Common treats a cancelled recognition as not handed over: the recording is held before the
   * hand-over is routed, because Common's wait for the words does not count a cancel (Escape, a language change) as lost and would
   * send the typed words alone. Check at the next raise of the library; then a routed send can wait for the words itself again.
   */
  send(segments: RequestSegment[]): void {
    if (this.composer().holdSendForRecording()) {
      this.handOver.clearMessages();
      this.errorKey.set(null);
      this.started.set(false);
      return;
    }

    if (this.handOver.routeSend()) {
      this.spoken.silenceByPerson();
      this.errorKey.set(null);
      return;
    }

    this.start(segments, true);
  }

  /** The bar draws no answer: it goes to the named page of its own run itself. */
  private showWished({ runId, wish }: WishedPage): void {
    const started = this.startedRun();
    if (runId !== started?.id) return;
    if (!wish.jump) this.sayStayed(PAGE_SHOW_KEYS.stayed);
    else void this.pages.show(wish, runId, true, started.heard);
  }

  /** Why a page did not open is said here, and the chat window with its button opens. */
  private sayStayed(key: string): void {
    this.errorKey.set(key);
    if (this.hosted() && !this.answerShown()) this.toggleAnswer();
  }

  onConversation(active: boolean): void {
    this.talking = active;
    if (!active) {
      this.watch.stop();
      return;
    }

    if (this.lastRunId !== null) this.watch.follow(this.lastRunId);
    else this.takeCurrent();
  }

  /** typed: the segments come from the composer, which is then emptied and focused; a heard sentence leaves the field alone. */
  private start(segments: RequestSegment[], typed: boolean): void {
    this.busy.set(true);
    this.errorKey.set(null);
    this.started.set(false);
    this.stopAsked = false;
    const continued = this.hosted() ? this.lastRunId : null;
    const conversation = this.conversation;
    this.sends++;
    this.spoken.prepare();
    this.service
      .start(segments, continued)
      .pipe(takeUntil(this.channel.signedOut), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (run) => {
          if (typed) this.composer().clear();
          if (this.stopAsked) this.cancelRun(run.id);
          else {
            this.spoken.follow(run.id);
            this.startedRun.set({ id: run.id, heard: !typed });
          }
          if (this.talking) this.watch.follow(run.id, run.status);
          this.sends++;
          this.handOver.runState(run.id, run.status);
          this.started.set(true);
          this.busy.set(false);
          if (this.hosted()) {
            if (conversation === this.conversation) this.lastRunId = run.id;
            else this.takeCurrent();
            this.channel.announceAccepted(run.id, continued);
            this.answerShown.set(true);
            this.shell.sent(run.id);
          }
          if (typed) afterNextRender(() => this.composer().focus(), { injector: this.injector });
        },
        error: (error: unknown) => {
          this.spoken.refused();
          const expired = continued !== null && error instanceof HttpErrorResponse && error.status === HTTP_NOT_FOUND;
          if (expired) this.forgetConversation();
          const waiting = waitingRunIdOf(error);
          if (waiting !== null && this.hosted()) this.showWaiting(waiting, conversation);
          this.errorKey.set(expired ? CONVERSATION_EXPIRED_KEY : runErrorKey(error));
          this.busy.set(false);
        },
      });
  }

  private sendHeard(turn: ConversationTurn): boolean {
    if (!this.takesRequests() || this.busy() || this.handOver.pending() || this.watch.working() || this.watch.cardOpen()) return false;
    this.start([{ kind: HEARD_SEGMENT_KIND, text: turn.text }], false);
    return true;
  }

  private stopHeard(): void {
    this.spoken.silenceByPerson();
    if (this.busy()) this.stopAsked = true;
    else if (this.watch.working() && this.lastRunId !== null) this.cancelRun(this.lastRunId);
  }

  private cancelRun(runId: string): void {
    this.service
      .cancel(runId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ error: () => undefined });
  }

  private refreshSpeech(): void {
    if (this.session.state()?.state === SIGNED_IN) this.composer().speech.refresh();
  }

  private shownAgain(): void {
    if (!this.hosted()) return;
    if (!this.takesRequests()) return;
    this.dropCardHint();
    this.composer().focus();
  }

  private dropCardHint(): void {
    if (this.errorKey() === ERROR_CARD_WAITING_KEY) this.errorKey.set(null);
  }

  private signedOut(): void {
    this.composer().speech.cancel();
    this.composer().clear();
    this.forgetConversation();
    this.busy.set(false);
    this.composer().endConversation();
    this.errorKey.set(null);
    this.started.set(false);
    this.answerShown.set(false);
    // The server has confirmed the end, so it counts even when the state cannot be read now.
    this.session.markSignedOut();
    this.session.load().subscribe();
  }

  private showWaiting(runId: string, conversation: number): void {
    this.sends++;
    this.handOver.runState(runId, AWAITING_CONFIRMATION);
    if (this.talking) this.watch.follow(runId, AWAITING_CONFIRMATION);
    if (conversation === this.conversation) this.lastRunId = runId;
    else this.takeCurrent();
    this.answerShown.set(true);
    this.channel.announceCardWaiting();
    this.shell.sent(runId);
  }

  /** The main window started a run (help with a promise): the next request of this bar continues it. The bar does not read it aloud. */
  private continueRun(runId: string): void {
    if (!this.hosted()) return;
    this.sends++;
    this.lastRunId = runId;
    if (this.talking) this.watch.follow(runId);
  }

  private takeCurrent(): void {
    if (!this.hosted() || !this.takesRequests()) return;
    const conversation = this.conversation;
    const sends = this.sends;
    this.service
      .current()
      .pipe(retryTransient(), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (runIds) => {
          if (conversation !== this.conversation || sends !== this.sends) return;
          this.lastRunId = runIds.at(-1) ?? null;
          if (this.talking && this.lastRunId !== null && this.lastRunId !== this.watch.watched()) this.watch.follow(this.lastRunId);
          this.readRunState(conversation, sends);
        },
        error: () => undefined,
      });
  }

  private readRunState(conversation: number, sends: number): void {
    if (!this.handOver.listening()) return;
    const runId = this.lastRunId;
    if (runId === null) {
      this.handOver.forgetRuns();
      return;
    }

    this.service
      .read(runId, 0)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (run) => {
          if (conversation === this.conversation && sends === this.sends) this.handOver.runState(runId, run.status);
        },
        error: () => undefined,
      });
  }

  private forgetConversation(): void {
    this.lastRunId = null;
    this.conversation++;
    this.watch.stop();
  }

  private followAccess(ready: boolean): void {
    const composer = this.composer();
    if (!ready) {
      this.spoken.silence();
      composer.speech.cancel();
      return;
    }
    composer.speech.refresh();
    composer.focus();
    this.takeCurrent();
  }
}
