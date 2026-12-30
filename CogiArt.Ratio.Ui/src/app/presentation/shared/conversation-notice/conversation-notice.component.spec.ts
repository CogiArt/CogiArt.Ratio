// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The notice before the first spoken conversation: the line that says more text follows below the visible part.
 */
import { TestBed } from '@angular/core/testing';
import { ratioTestProviders } from '../../../testing/ratio-test-providers.testing';
import { ConversationNoticeComponent } from './conversation-notice.component';

const MORE = 'ratio-notice-more';

describe('the notice of the spoken conversation', () => {
  it('draws the line while text is left below and takes it away at the end', () => {
    TestBed.configureTestingModule({ imports: [ConversationNoticeComponent], providers: ratioTestProviders() });
    const fixture = TestBed.createComponent(ConversationNoticeComponent);
    fixture.detectChanges();
    const text = (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('#ratio-conversation-notice-text')!;
    let scrolled = 0;
    Object.defineProperties(text, { scrollHeight: { value: 101 }, clientHeight: { value: 72 }, scrollTop: { get: () => scrolled } });
    const scrollTo = (top: number): void => {
      scrolled = top;
      text.dispatchEvent(new Event('scroll'));
      fixture.detectChanges();
    };

    scrollTo(0);
    expect(text.classList).toContain(MORE);

    scrollTo(29);
    expect(text.classList).not.toContain(MORE);
  });
});
