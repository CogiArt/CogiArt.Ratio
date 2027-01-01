// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The card below a conversation that leads to the «Über mich» card with what the conversation says about the owner. It shows only
 * inside a frame that can take the way there. It reads and saves no value itself: the page it leads to reads them, and the «Über mich»
 * card saves them into empty fields because the owner clicked here, which this card remembers.
 * @param conversationId - The conversation
 */
import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { Router } from '@angular/router';
import { KC_FRAME_OUTSIDE } from '@cogiart/common/frame/outside';
import { TranslateModule } from '@ngx-translate/core';
import { AboutMeClickService } from '../../../application/about-me/about-me-click.service';
import { ABOUT_ME_PAGE } from '../../../domain/constants/about-me.constants';

@Component({
  selector: 'ratio-about-me-offer',
  imports: [TranslateModule],
  templateUrl: './about-me-offer.component.html',
  styleUrl: './about-me-offer.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AboutMeOfferComponent {
  private readonly outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  private readonly router = inject(Router);
  private readonly click = inject(AboutMeClickService);

  readonly conversationId = input.required<string>();
  protected readonly offered = !!(this.outside?.suggestAboutMe || this.outside?.chat);

  protected open(): void {
    const id = this.conversationId();
    this.click.remember(id);
    if (this.outside?.suggestAboutMe) {
      void this.router.navigate(['/', 'conversations', id, ABOUT_ME_PAGE]);
      return;
    }

    this.outside?.chat?.open(ABOUT_ME_PAGE, id);
  }
}
