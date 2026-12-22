// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The bar page /bar: the Ratio bar alone (the request composer with the brain role icon and stripe, the microphone and the send button)
 * without header, footer, navigation or conversation, for the client shell that frames it. The owner writes or dictates a request and
 * sends it; the page starts the run through RunsService exactly like the main page does (the segments the composer emits, no earlier
 * run to continue), clears the composer once the request was accepted and shows one confirmation line. The page does not poll and keeps
 * no conversation. It owns its own composer, so the draft of the main page is never touched. The page background is transparent (class
 * on the html element while the page lives) and the field has the focus when the page opens and after each send.
 * In a plain browser the confirmation links to the main page, where the run appears in the conversation. Inside the client shell
 * (KcShellHostService) the page reports ready at once, the composer shows grip, fold, settings and conversation toggle, each sent to
 * the shell through ShellSignalService, an accepted run is signalled with its id, and the confirmation offers to show or hide the
 * answer instead of the link. The route has no guard there: while there is no session the access frame shows the state (the composer
 * is only hidden, so the draft survives), and the session is checked again when the window gets the focus or becomes visible.
 * @param busy - True while the start request is on its way
 * @param errorKey - The i18n key of the last failure, or null
 * @param started - True after a request was accepted, until the next send
 * @param answerShown - What the bar last asked the shell for: the answer is shown
 * @param access - Whether the bar can take a request, else why not; always ready in a plain browser
 */
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, afterNextRender, afterRenderEffect, computed, inject, Injector, signal, untracked, viewChild } from '@angular/core';
import { DOCUMENT } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { SessionStateName, SessionStateService } from '@cogiart/common/auth';
import { KcShellHostService } from '@cogiart/common/core';
import { TranslateModule } from '@ngx-translate/core';
import { runErrorKey } from '../../application/runs/run-error-key.helper';
import { RunsService } from '../../application/runs/runs.service';
import { ShellSignalService } from '../../application/shell/shell-signal.service';
import { provideBarSpeechSettingsOpener } from '../../application/speech/provide-bar-speech-settings-opener';
import { RATIO_URL } from '../../domain/constants/app-paths.constants';
import { BAR_PAGE_CLASS, BarAccessState, PAGE_VISIBLE } from '../../domain/constants/bar-page.constants';
import { WORKING_KEY } from '../../domain/constants/run.constants';
import { BarAccess } from '../../domain/models/bar/bar-access.type';
import { RequestSegment } from '../../domain/models/runs/request-segment.interface';
import { RequestComposerComponent } from '../shared/request-composer/request-composer.component';
import { BarAccessFrameComponent } from './bar-access-frame/bar-access-frame.component';

const SIGNED_IN: SessionStateName = 'SignedIn';
const SETUP_REQUIRED: SessionStateName = 'SetupRequired';

@Component({
  selector: 'ratio-bar-page',
  imports: [TranslateModule, RouterLink, RequestComposerComponent, BarAccessFrameComponent],
  providers: [provideBarSpeechSettingsOpener()],
  templateUrl: './bar-page.component.html',
  styleUrl: './bar-page.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(window:focus)': 'recheckSession()',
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
  readonly shell = inject(ShellSignalService);
  readonly hosted = inject(KcShellHostService).isHosted;

  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly started = signal(false);
  readonly activityKey = computed(() => (this.busy() ? WORKING_KEY : null));
  readonly ratioUrl = RATIO_URL;
  readonly answerShown = signal(false);
  readonly access = computed<BarAccess>(() => {
    if (!this.hosted()) return BarAccessState.READY;
    const state = this.session.state()?.state;
    if (state === SIGNED_IN) return BarAccessState.READY;
    if (this.session.errorKey() !== null) return BarAccessState.UNREACHABLE;
    if (state === undefined) return BarAccessState.LOADING;
    return state === SETUP_REQUIRED ? BarAccessState.SETUP_REQUIRED : BarAccessState.SIGNED_OUT;
  });
  readonly takesRequests = computed(() => this.access() === BarAccessState.READY);
  readonly blockedState = computed(() => {
    const access = this.access();
    return access === BarAccessState.READY ? null : access;
  });

  constructor() {
    const root = this.document.documentElement;
    root.classList.add(BAR_PAGE_CLASS);
    this.destroyRef.onDestroy(() => root.classList.remove(BAR_PAGE_CLASS));
    afterNextRender(() => this.composer().focus());
    afterRenderEffect(() => {
      const ready = this.takesRequests();
      if (this.hosted()) untracked(() => this.followAccess(ready));
    });
  }

  ngOnInit(): void {
    this.shell.ready();
    this.recheckSession();
  }

  recheckSession(): void {
    if (!this.hosted()) return;
    if (this.session.state()?.state === SIGNED_IN) this.composer().speech.refresh();
    this.session.load().subscribe();
  }

  onVisibilityChange(): void {
    if (this.document.visibilityState === PAGE_VISIBLE) this.recheckSession();
  }

  onEscape(): void {
    this.answerShown.set(false);
    this.shell.escape();
  }

  toggleAnswer(): void {
    this.answerShown.update((shown) => !shown);
    this.shell.toggleAnswer();
  }

  send(segments: RequestSegment[]): void {
    this.busy.set(true);
    this.errorKey.set(null);
    this.started.set(false);
    this.service
      .start(segments, null)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (run) => {
          this.composer().clear();
          this.started.set(true);
          this.busy.set(false);
          if (this.hosted()) {
            this.answerShown.set(true);
            this.shell.sent(run.id);
          }
          afterNextRender(() => this.composer().focus(), { injector: this.injector });
        },
        error: (error: unknown) => {
          this.errorKey.set(runErrorKey(error));
          this.busy.set(false);
        },
      });
  }

  private followAccess(ready: boolean): void {
    const composer = this.composer();
    if (!ready) {
      composer.speech.cancel();
      return;
    }
    composer.speech.refresh();
    composer.focus();
  }
}
