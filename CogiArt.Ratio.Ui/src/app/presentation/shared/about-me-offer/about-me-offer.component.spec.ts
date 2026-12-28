// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { KC_FRAME_OUTSIDE, KcFrameOutside } from '@cogiart/common/frame/outside';
import { TranslateModule } from '@ngx-translate/core';
import { AboutMeOfferComponent } from './about-me-offer.component';

const ID = '11111111-1111-1111-1111-111111111111';

describe('the offer to enter into About me', () => {
  function render(outside: Partial<KcFrameOutside> | null) {
    TestBed.configureTestingModule({
      imports: [AboutMeOfferComponent, TranslateModule.forRoot()],
      providers: [provideRouter([]), { provide: KC_FRAME_OUTSIDE, useValue: outside }],
    });
    const fixture = TestBed.createComponent(AboutMeOfferComponent);
    fixture.componentRef.setInput('conversationId', ID);
    fixture.detectChanges();
    return () => (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('#ratio-about-me-offer-open');
  }

  it('is not there without a frame', () => {
    expect(render(null)()).toBeNull();
  });

  it('leads to the handover page in the main window and hands on nothing itself', () => {
    const suggestAboutMe = vi.fn();
    const button = render({ suggestAboutMe });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    button()!.click();

    expect(navigate).toHaveBeenCalledWith(['/', 'conversations', ID, 'about-me']);
    expect(suggestAboutMe).not.toHaveBeenCalled();
  });

  it('asks the frame for the page from the chat window, with the conversation alone', () => {
    const open = vi.fn();
    const button = render({ chat: { open } as unknown as KcFrameOutside['chat'] });

    button()!.click();

    expect(open).toHaveBeenCalledWith('about-me', ID);
  });
});
