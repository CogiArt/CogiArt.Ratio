// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { conversationChannelProvider, fakeConversationChannel } from '../../testing/conversation-channel.testing';
import { AboutMeClickService } from './about-me-click.service';

const ID = '11111111-1111-1111-1111-111111111111';
const OTHER = '22222222-2222-2222-2222-222222222222';

describe('the click that saves to About me', () => {
  let channel: ReturnType<typeof fakeConversationChannel>;
  let service: AboutMeClickService;

  beforeEach(() => {
    vi.useFakeTimers();
    channel = fakeConversationChannel();
    TestBed.configureTestingModule({ providers: [conversationChannelProvider(channel)] });
    service = TestBed.inject(AboutMeClickService);
  });

  afterEach(() => vi.useRealTimers());

  function taken(id = ID): boolean[] {
    const answers: boolean[] = [];
    service.take(id).subscribe((answer) => answers.push(answer));
    return answers;
  }

  it('counts once in the same window', () => {
    service.remember(ID);
    expect(taken()).toEqual([true]);
    const again = taken();
    vi.advanceTimersByTime(1000);
    expect(again).toEqual([false]);
  });

  it('asks the other windows and takes their yes for this conversation alone', () => {
    const answers = taken();
    expect(channel.askForAboutMeClick).toHaveBeenCalledWith(ID);
    channel.aboutMeClicked.next(OTHER);
    expect(answers).toEqual([]);
    channel.aboutMeClicked.next(ID);
    expect(answers).toEqual([true]);
  });

  it('says no after a second without an answer', () => {
    const answers = taken();
    vi.advanceTimersByTime(999);
    expect(answers).toEqual([]);
    vi.advanceTimersByTime(1);
    expect(answers).toEqual([false]);
    channel.aboutMeClicked.next(ID);
    expect(answers).toEqual([false]);
  });

  it('answers another window once, and only for the clicked conversation', () => {
    service.remember(ID);
    channel.aboutMeAsked.next(OTHER);
    expect(channel.announceAboutMeClicked).not.toHaveBeenCalled();
    channel.aboutMeAsked.next(ID);
    channel.aboutMeAsked.next(ID);
    expect(channel.announceAboutMeClicked).toHaveBeenCalledExactlyOnceWith(ID);
  });

  it('forgets the click after a minute', () => {
    service.remember(ID);
    vi.advanceTimersByTime(60_001);
    channel.aboutMeAsked.next(ID);
    expect(channel.announceAboutMeClicked).not.toHaveBeenCalled();
  });

  it('forgets the click when the owner signs out', () => {
    service.remember(ID);
    channel.signedOut.next();
    channel.aboutMeAsked.next(ID);
    expect(channel.announceAboutMeClicked).not.toHaveBeenCalled();
  });
});
