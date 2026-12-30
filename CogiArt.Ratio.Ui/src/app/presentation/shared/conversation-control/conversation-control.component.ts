// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The button «Gespräch» in the bar of the request composer, with the level of the microphone beside it while the mode is on.
 * @param pressed - True while the mode is on
 * @param level - Lit bars of the level meter
 * @param hearing - True while the microphone is open; only then the meter is drawn, so the state word has the room otherwise
 * @param toggled - The button was used; emitted inside the click, so the page may open the audio there
 */
import { ChangeDetectionStrategy, Component, ElementRef, input, output, viewChild } from '@angular/core';
import { KcIconCommandDirective } from '@cogiart/common/core';
import { SpeechLimits } from '@cogiart/common/speech';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faHeadset } from '@fortawesome/free-solid-svg-icons';
import { TranslateModule } from '@ngx-translate/core';
import { CONVERSATION_BUTTON_KEY } from '../../../domain/constants/spoken-conversation.constants';

@Component({
  selector: 'ratio-conversation-control',
  imports: [TranslateModule, FaIconComponent, KcIconCommandDirective],
  templateUrl: './conversation-control.component.html',
  styleUrl: './conversation-control.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConversationControlComponent {
  readonly pressed = input(false);
  readonly level = input(0);
  readonly hearing = input(false);
  readonly toggled = output<void>();
  private readonly button = viewChild.required<ElementRef<HTMLButtonElement>>('button');

  readonly icon = faHeadset;
  readonly labelKey = CONVERSATION_BUTTON_KEY;
  readonly bars: readonly number[] = Array.from({ length: SpeechLimits.LEVEL_BAR_COUNT }, (_, index) => index);

  focus(): void {
    this.button().nativeElement.focus();
  }
}
