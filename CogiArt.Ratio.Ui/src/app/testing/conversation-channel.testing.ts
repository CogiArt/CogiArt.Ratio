// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Stand-in for the conversation channel between bar and panel in specs: what the other window announces is a subject a spec fires, what
 * this window posts is a spy.
 */
import { Provider } from '@angular/core';
import { merge, Subject } from 'rxjs';
import { ConversationChannelService } from '../application/panel/conversation-channel.service';
import { RunActivity } from '../domain/models/panel/run-activity.interface';
import { AcceptedRun } from '../domain/models/panel/accepted-run.interface';
import { WishedPage } from '../domain/models/panel/wished-page.interface';

export function fakeConversationChannel() {
  const cleared = new Subject<void>();
  const signedOut = new Subject<void>();
  return {
    accepted: new Subject<AcceptedRun>(),
    pageWished: new Subject<WishedPage>(),
    cleared,
    closed: new Subject<void>(),
    cardWaiting: new Subject<void>(),
    signedOut,
    emptied: merge(cleared, signedOut),
    signedIn: new Subject<void>(),
    cardSettled: new Subject<void>(),
    activity: new Subject<RunActivity>(),
    warningUnheard: new Subject<string>(),
    announceWarningUnheard: vi.fn(),
    warningAsked: new Subject<void>(),
    askForWarnings: vi.fn(),
    warningPlayed: new Subject<string>(),
    announceWarningPlayed: vi.fn(),
    aboutMeAsked: new Subject<string>(),
    askForAboutMeClick: vi.fn(),
    aboutMeClicked: new Subject<string>(),
    announceAboutMeClicked: vi.fn(),
    speaking: new Subject<void>(),
    announceSpeaking: vi.fn(),
    speakingEnded: new Subject<void>(),
    announceSpeakingEnded: vi.fn(),
    recordingStarted: new Subject<string>(),
    recordingEnded: new Subject<string>(),
    announceRecordingStarted: vi.fn(),
    announceRecordingEnded: vi.fn(),
    announceSignedIn: vi.fn(),
    announceCardSettled: vi.fn(),
    announceActivity: vi.fn(),
    announceSignedOut: vi.fn(),
    signedOutElsewhere: vi.fn(),
    announceCardWaiting: vi.fn(),
    announceAccepted: vi.fn(),
    announcePageWished: vi.fn(),
    announceCleared: vi.fn(),
    announceClosed: vi.fn(),
  };
}

export const conversationChannelProvider = (channel: ReturnType<typeof fakeConversationChannel>): Provider => ({
  provide: ConversationChannelService,
  useValue: channel,
});
