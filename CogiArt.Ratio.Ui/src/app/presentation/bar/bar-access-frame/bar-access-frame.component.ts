// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The bar inside the client shell while there is no session to write with: the shared frame with grip and fold, the state (loading,
 * signed out, setup required, API unreachable) and the command that helps (sign in through the shell, or try again).
 * @param access - Which state is shown
 * @param moveStarted - The primary button went down on the grip
 * @param foldRequested - The fold command was used
 * @param escaped - Escape was pressed
 * @param signInRequested - The sign-in command was used
 * @param retryRequested - The retry command was used
 */
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { KcBarComponent, KcBarEscapeScope, KcBarReplaceDirective } from '@cogiart/common/bar';
import { TranslateModule } from '@ngx-translate/core';
import { BAR_ACCESS_TEXT_KEYS, BAR_SIGN_IN_STATES, BarAccessState } from '../../../domain/constants/bar-page.constants';
import { BarAccess } from '../../../domain/models/bar/bar-access.type';

@Component({
  selector: 'ratio-bar-access-frame',
  imports: [TranslateModule, KcBarComponent, KcBarReplaceDirective],
  templateUrl: './bar-access-frame.component.html',
  styleUrl: './bar-access-frame.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BarAccessFrameComponent {
  readonly access = input.required<Exclude<BarAccess, 'ready'>>();
  readonly moveStarted = output<void>();
  readonly foldRequested = output<void>();
  readonly escaped = output<void>();
  readonly signInRequested = output<void>();
  readonly retryRequested = output<void>();

  readonly escapeScope = KcBarEscapeScope.DOCUMENT;
  readonly textKey = computed(() => BAR_ACCESS_TEXT_KEYS[this.access()]);
  readonly offersSignIn = computed(() => BAR_SIGN_IN_STATES.includes(this.access()));
  readonly offersRetry = computed(() => this.access() === BarAccessState.UNREACHABLE);
}
