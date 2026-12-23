// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The hand-over of bar text between the apps (shell contract 2) as the hosted bar page uses it; without a shell of contract 2 it does
 * nothing. While the owner writes it guesses the role the text is meant for and changes only the icon and colour; the window switches
 * only on send (the guessed app) or on a click on the role icon (the next app of the ring; with a shell that switches roles an empty
 * field, or an app that takes no text, switches the window there without moving anything, otherwise the text is moved and that choice
 * stays for this text).
 * It switches nothing while the bar is locked: a request on its way, a run that works or waits for a card (the bar's own accepted
 * request, what panel and main page announce, and a read when the bar is shown) or a closed block in the composer, which is never
 * split from the words around it. A text another app hands over lands as one pasted block, whatever origins it claims and whether or not
 * the shell proved them: Ratio's UI saw no input event for it, so it never counts as the owner's words (AGENTS.md rule 6). Only the
 * switch KEEP_PROVEN_HAND_OVER_ORIGINS (shipped off, an owner decision) lets a proven one keep its origins (received). It is never
 * sent by itself, also with mode send: the owner presses Enter. Nothing is applied during an input-method composition. A text committed
 * during a composition, a request on its way or an own hand-over waits until that is over, so clearing or releasing the composer
 * never takes it along.
 * @param context - The composer, the busy state, the last error and the access state of the bar page
 * @param shownRole - The role whose icon and colour the bar shows
 * @param switchable - True while the role icon is a button
 * @param noticeKey - The i18n key of the hint about a received text, or null
 */
import { afterRenderEffect, computed, DestroyRef, inject, Injectable, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { guessRole, KcBarRole, KcBarRoleName, KcHandOver, KcHandOverReasons, KcHandOverRefusal, KcHandOverService, KcHandOverTargetService } from '@cogiart/common/bar';
import { KcShellBridgeService, KcShellHandOverMode } from '@cogiart/common/core';
import { ConversationChannelService } from '../../application/panel/conversation-channel.service';
import { BAR_SIGN_IN_STATES, BarAccessState, HAND_OVER_MAX_MESSAGE_CHARS, HAND_OVER_RECEIVED_KEY } from '../../domain/constants/bar-page.constants';
import { received } from '../../domain/helpers/received-segments.helper';
import { AWAITING_CONFIRMATION, ERROR_CARD_WAITING_KEY, RunStatus, WORKING } from '../../domain/constants/run.constants';
import { BarHandOverContext } from './bar-hand-over-context.interface';
import { HAND_OVER_KEEPS_PROVEN_ORIGINS } from './hand-over-policy.token';

const SPEECH_IDLE = 'idle';

@Injectable()
export class BarHandOverService {
  private readonly bridge = inject(KcShellBridgeService);
  private readonly handOver = inject(KcHandOverService);
  private readonly target = inject(KcHandOverTargetService);
  private readonly channel = inject(ConversationChannelService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly keepsProvenOrigins = inject(HAND_OVER_KEEPS_PROVEN_ORIGINS);
  private context: BarHandOverContext | null = null;
  private readonly manual = signal<KcBarRoleName | null>(null);
  private readonly openRuns = signal<ReadonlySet<string>>(new Set());
  private readonly waitingCommits: KcHandOver[] = [];
  private checkedId: string | null = null;
  private hadText = false;
  private wasPending = false;

  readonly shownRole = signal<KcBarRoleName>(KcBarRole.CONDUCT);
  readonly switchable = signal(false);
  readonly noticeKey = signal<string | null>(null);
  readonly pending = this.handOver.pending;
  readonly failureKey = this.handOver.failureKey;
  readonly failureParams = this.handOver.failureParams;
  readonly failureDetailKey = this.handOver.failureDetailKey;
  readonly shownRoleName = computed(() => {
    const role = this.shownRole();
    return role === KcBarRole.CONDUCT ? null : (this.bridge.roles()?.find((entry) => entry.role === role)?.name ?? null);
  });

  constructor() {
    this.channel.activity.pipe(takeUntilDestroyed()).subscribe(({ runId, open }) => this.mark(runId, open));
    this.channel.cleared.pipe(takeUntilDestroyed()).subscribe(() => this.forgetRuns());
    this.channel.signedOut.pipe(takeUntilDestroyed()).subscribe(() => this.signedOut());
  }

  connect(context: BarHandOverContext): void {
    this.context = context;
    afterRenderEffect(() => this.refresh(context));
  }

  listen(): void {
    const leave = this.target.register({
      check: (handOver) => this.check(handOver),
      commit: (handOver) => this.commit(handOver),
    });
    this.destroyRef.onDestroy(leave);
  }

  listening(): boolean {
    return this.bridge.listening();
  }

  /** The state of the owner's newest run; the server allows one open run and it is the newest, so it replaces what was known. */
  runState(runId: string, status: RunStatus): void {
    const open = status === WORKING || status === AWAITING_CONFIRMATION;
    this.openRuns.set(new Set(open ? [runId] : []));
  }

  forgetRuns(): void {
    this.openRuns.set(new Set());
  }

  private mark(runId: string, open: boolean): void {
    this.openRuns.update((runs) => {
      const next = new Set(runs);
      if (open) next.add(runId);
      else next.delete(runId);
      return next;
    });
  }

  /** Drops the failure of an earlier hand-over or switch and the hint about a received text, as every new send does. */
  clearMessages(): void {
    this.handOver.clearFailure();
    this.noticeKey.set(null);
  }

  /** Hands the text over instead of sending it here when it is meant for another app; false means the page sends it itself. */
  routeSend(): boolean {
    this.clearMessages();
    const context = this.context;
    if (context === null || !this.active() || this.locked(context)) return false;
    const composer = context.composer();
    const to = guessRole(composer.guessRuns(), this.state(true), this.handOver.availableRoles()).role;
    if (to === KcBarRole.CONDUCT) return false;
    void this.handOver.send(composer.handOverSource(), to, KcShellHandOverMode.SEND);
    return true;
  }

  pressRoleIcon(): void {
    const context = this.context;
    if (context === null || !this.active() || this.locked(context) || this.handOver.pending()) return;
    const composer = context.composer();
    if (composer.composing()) return;
    const roles = this.ringRoles();
    const next = roles[(roles.indexOf(this.shownRole()) + 1) % roles.length];
    const switches = next !== KcBarRole.CONDUCT && this.handOver.switchableRoles().includes(next);
    const staysHere = switches && (!composer.hasText() || !this.handOver.availableRoles().includes(next));
    if (!staysHere) {
      this.manual.set(next);
      this.shownRole.set(next);
    }
    this.noticeKey.set(null);
    if (next === KcBarRole.CONDUCT || (!switches && !composer.hasText())) return;
    void this.handOver.pressRole(composer.handOverSource(), next);
  }

  /** The roles the icon steps through, this page's own first, then as the shell lists them; with a shell that switches roles also those that take no text. */
  private ringRoles(): readonly KcBarRoleName[] {
    const switchable = this.handOver.switchableRoles();
    return switchable.length > 1 ? switchable : this.handOver.availableRoles();
  }

  private refresh(context: BarHandOverContext): void {
    const composer = context.composer();
    composer.draft();
    composer.segments();
    const busy = context.busy();
    const hasText = composer.hasText();
    const composing = composer.composing();
    const pending = this.handOver.pending();
    const active = this.active();
    const locked = this.locked(context);
    this.manual();
    this.handOver.availableRoles();
    this.handOver.switchableRoles();
    untracked(() => {
      if (this.hadText && !hasText) {
        this.manual.set(null);
        this.noticeKey.set(null);
        this.handOver.clearFailure();
      }
      this.hadText = hasText;
      if (this.wasPending && !pending) composer.focus();
      this.wasPending = pending;
      if (composing || pending) return;
      if (!busy) this.waitingCommits.splice(0).forEach((handOver) => this.take(handOver));
      this.switchable.set(active && !locked);
      this.shownRole.set(active && !locked ? guessRole(composer.guessRuns(), this.state(false), this.handOver.availableRoles()).role : KcBarRole.CONDUCT);
    });
  }

  private state(atSend: boolean) {
    return { current: KcBarRole.CONDUCT, locked: false, manual: this.manual(), atSend };
  }

  private active(): boolean {
    return this.bridge.listening() && this.ringRoles().length > 1;
  }

  private locked(context: BarHandOverContext): boolean {
    return this.occupied(context) || context.composer().segments().length > 0;
  }

  private occupied(context: BarHandOverContext): boolean {
    return context.busy() || this.openRuns().size > 0 || context.errorKey() === ERROR_CARD_WAITING_KEY;
  }

  private check(handOver: KcHandOver): KcHandOverRefusal | null {
    const context = this.context;
    if (context === null) return KcHandOverReasons.NOT_READY;
    const access = context.access();
    if (access !== BarAccessState.READY) return BAR_SIGN_IN_STATES.includes(access) ? KcHandOverReasons.SIGNED_OUT : KcHandOverReasons.NOT_READY;
    const composer = context.composer();
    if (this.occupied(context) || composer.composing() || composer.speech.phase() !== SPEECH_IDLE) return KcHandOverReasons.BUSY;
    const queued = this.waitingCommits.reduce((sum, waiting) => sum + waiting.text.length, 0);
    if (composer.length() + queued + handOver.text.length > HAND_OVER_MAX_MESSAGE_CHARS) return KcHandOverReasons.TOO_LONG;
    this.checkedId = handOver.id;
    return null;
  }

  private commit(handOver: KcHandOver): void {
    const context = this.context;
    if (context === null || handOver.id !== this.checkedId) return;
    if (context.composer().composing() || context.busy() || this.handOver.pending()) this.waitingCommits.push(handOver);
    else {
      this.handOver.clearFailure();
      this.take(handOver);
    }
  }

  private take(handOver: KcHandOver): void {
    const composer = this.context?.composer();
    if (!composer) return;
    composer.receive(received(handOver, this.keepsProvenOrigins));
    this.manual.set(null);
    this.noticeKey.set(HAND_OVER_RECEIVED_KEY);
    composer.focus();
  }

  private signedOut(): void {
    this.checkedId = null;
    this.waitingCommits.length = 0;
    this.forgetRuns();
    this.manual.set(null);
    this.noticeKey.set(null);
    this.handOver.clearFailure();
  }
}
