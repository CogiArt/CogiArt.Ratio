// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the input bar, the chat panel and the main page tell each other, only run ids and events (the main page inside the client shell
 * hears what the bar announces): the bar announces an accepted run (with the run it
 * continued, or null for a new conversation) or that a request was refused because a card waits (the panel then shows the current
 * conversation), the panel and the main page announce per run whether it works or waits (id and flag, so the bar switches no role
 * meanwhile), the panel announces a new conversation and that it was closed, and a sign-out is announced so every other window
 * empties itself at once (the event only, no content). A sign-in or setup is announced the same way so the other windows read the
 * session state again, and panel and main page say when a card they showed no longer waits (event only; the bar drops its hint about
 * it), and a window that starts to read aloud says so, so the others stop their voice, and says when it stopped again (the events only). A window that records says when the
 * recording begins and ends (with a random id of its recorder, never content), so no window speaks into that microphone. A window says of which run a warning was to be read aloud but
 * not heard, and when it was played after all (the run id only);
 * a window that opens later asks for the former once (event only). The page that hands a conversation on to «About me» asks whether the
 * owner clicked for it, and the window of the click says so (the conversation id only). Anything else that arrives on the channel is ignored. No message can confirm, send or cancel anything.
 */
import { inject, Injectable } from '@angular/core';
import { filter, map, merge, Observable, Subject } from 'rxjs';
import {
  ABOUT_ME_ASKED_MESSAGE,
  ABOUT_ME_CLICKED_MESSAGE,
  CARD_SETTLED_MESSAGE,
  CARD_WAITING_MESSAGE,
  CONVERSATION_CLEARED_MESSAGE,
  PAGE_WISHED_MESSAGE,
  PANEL_CLOSED_MESSAGE,
  RECORDING_ENDED_MESSAGE,
  RECORDING_STARTED_MESSAGE,
  RUN_ACCEPTED_MESSAGE,
  RUN_ACTIVITY_MESSAGE,
  RUN_ID_PATTERN,
  SIGNED_IN_MESSAGE,
  SIGNED_OUT_MESSAGE,
  SPEAKING_ENDED_MESSAGE,
  SPEAKING_MESSAGE,
  WARNING_ASKED_MESSAGE,
  WARNING_PLAYED_MESSAGE,
  WARNING_UNHEARD_MESSAGE,
} from '../../domain/constants/panel.constants';
import { AcceptedRun } from '../../domain/models/panel/accepted-run.interface';
import { RunActivity } from '../../domain/models/panel/run-activity.interface';
import { WishedPage } from '../../domain/models/panel/wished-page.interface';
import { ConversationBroadcastChannel } from '../../infrastructure/broadcast/conversation-broadcast.channel';

const RECORDER_FIELD = 'recorderId';
const RUN_FIELD = 'runId';
const CONVERSATION_FIELD = 'conversationId';

const fieldsOf = (data: unknown): Record<string, unknown> => (typeof data === 'object' && data !== null ? (data as Record<string, unknown>) : {});
const isRunId = (value: unknown): value is string => typeof value === 'string' && RUN_ID_PATTERN.test(value);

function acceptedRun(data: unknown): AcceptedRun | null {
  const { type, runId, continuedRunId } = fieldsOf(data);
  if (type !== RUN_ACCEPTED_MESSAGE || !isRunId(runId) || !(continuedRunId === null || isRunId(continuedRunId))) return null;
  return { runId, continuedRunId };
}

/** A name of the library's list, never an address: the one that shows it checks it against that list. */
function wishedPage(data: unknown): WishedPage | null {
  const { type, runId, role, page, jump } = fieldsOf(data);
  if (type !== PAGE_WISHED_MESSAGE || !isRunId(runId) || typeof role !== 'string' || typeof page !== 'string' || typeof jump !== 'boolean') return null;
  return { runId, wish: { role, page, jump } };
}

function runActivity(data: unknown): RunActivity | null {
  const { type, runId, open } = fieldsOf(data);
  return type === RUN_ACTIVITY_MESSAGE && isRunId(runId) && typeof open === 'boolean' ? { runId, open } : null;
}

function idOf(type: string, field: string, data: unknown): string | null {
  const fields = fieldsOf(data);
  const id = fields[field];
  return fields['type'] === type && isRunId(id) ? id : null;
}

@Injectable({ providedIn: 'root' })
export class ConversationChannelService {
  private readonly channel = inject(ConversationBroadcastChannel);

  readonly accepted: Observable<AcceptedRun> = this.channel.messages.pipe(
    map(acceptedRun),
    filter((run): run is AcceptedRun => run !== null),
  );
  /** The bar draws no answer: the window that does says which page a run of the bar names. */
  readonly pageWished: Observable<WishedPage> = this.channel.messages.pipe(
    map(wishedPage),
    filter((wished) => wished !== null),
  );
  readonly cleared: Observable<void> = this.event(CONVERSATION_CLEARED_MESSAGE);
  readonly closed: Observable<void> = this.event(PANEL_CLOSED_MESSAGE);
  readonly cardWaiting: Observable<void> = this.event(CARD_WAITING_MESSAGE);
  readonly signedOut: Observable<void> = this.event(SIGNED_OUT_MESSAGE);
  readonly signedIn: Observable<void> = this.event(SIGNED_IN_MESSAGE);
  readonly cardSettled: Observable<void> = this.event(CARD_SETTLED_MESSAGE);

  readonly speaking: Observable<void> = this.event(SPEAKING_MESSAGE);
  readonly speakingEnded: Observable<void> = this.event(SPEAKING_ENDED_MESSAGE);

  readonly recordingStarted: Observable<string> = this.ids(RECORDING_STARTED_MESSAGE, RECORDER_FIELD);
  readonly recordingEnded: Observable<string> = this.ids(RECORDING_ENDED_MESSAGE, RECORDER_FIELD);

  readonly warningUnheard: Observable<string> = this.ids(WARNING_UNHEARD_MESSAGE, RUN_FIELD);
  readonly warningPlayed: Observable<string> = this.ids(WARNING_PLAYED_MESSAGE, RUN_FIELD);

  readonly warningAsked: Observable<void> = this.event(WARNING_ASKED_MESSAGE);

  /** The page for «About me» asks whether the owner clicked for this conversation. */
  readonly aboutMeAsked: Observable<string> = this.ids(ABOUT_ME_ASKED_MESSAGE, CONVERSATION_FIELD);
  readonly aboutMeClicked: Observable<string> = this.ids(ABOUT_ME_CLICKED_MESSAGE, CONVERSATION_FIELD);

  private readonly emptiedHere = new Subject<void>();
  /** The conversation was cleared or the owner signed out, in whichever window, this one included. */
  readonly emptied: Observable<void> = merge(this.cleared, this.signedOut, this.emptiedHere);

  readonly activity: Observable<RunActivity> = this.channel.messages.pipe(
    map(runActivity),
    filter((activity) => activity !== null),
  );

  announceActivity(activity: RunActivity): void {
    this.channel.post({ type: RUN_ACTIVITY_MESSAGE, ...activity });
  }

  announceAccepted(runId: string, continuedRunId: string | null): void {
    this.channel.post({ type: RUN_ACCEPTED_MESSAGE, runId, continuedRunId });
  }

  announcePageWished({ runId, wish }: WishedPage): void {
    this.channel.post({ type: PAGE_WISHED_MESSAGE, runId, role: wish.role, page: wish.page, jump: wish.jump });
  }

  announceCleared(): void {
    this.channel.post({ type: CONVERSATION_CLEARED_MESSAGE });
    this.emptiedHere.next();
  }

  announceClosed(): void {
    this.channel.post({ type: PANEL_CLOSED_MESSAGE });
  }

  announceSignedOut(): void {
    this.channel.post({ type: SIGNED_OUT_MESSAGE });
    this.emptiedHere.next();
  }

  /** Another window ended the session and has told the others itself. */
  signedOutElsewhere(): void {
    this.emptiedHere.next();
  }

  announceSignedIn(): void {
    this.channel.post({ type: SIGNED_IN_MESSAGE });
  }

  announceCardSettled(): void {
    this.channel.post({ type: CARD_SETTLED_MESSAGE });
  }

  announceSpeaking(): void {
    this.channel.post({ type: SPEAKING_MESSAGE });
  }

  announceSpeakingEnded(): void {
    this.channel.post({ type: SPEAKING_ENDED_MESSAGE });
  }

  announceRecordingStarted(recorderId: string): void {
    this.channel.post({ type: RECORDING_STARTED_MESSAGE, recorderId });
  }

  announceRecordingEnded(recorderId: string): void {
    this.channel.post({ type: RECORDING_ENDED_MESSAGE, recorderId });
  }

  announceCardWaiting(): void {
    this.channel.post({ type: CARD_WAITING_MESSAGE });
  }

  announceWarningUnheard(runId: string): void {
    this.channel.post({ type: WARNING_UNHEARD_MESSAGE, runId });
  }

  announceWarningPlayed(runId: string): void {
    this.channel.post({ type: WARNING_PLAYED_MESSAGE, runId });
  }

  askForWarnings(): void {
    this.channel.post({ type: WARNING_ASKED_MESSAGE });
  }

  askForAboutMeClick(conversationId: string): void {
    this.channel.post({ type: ABOUT_ME_ASKED_MESSAGE, conversationId });
  }

  announceAboutMeClicked(conversationId: string): void {
    this.channel.post({ type: ABOUT_ME_CLICKED_MESSAGE, conversationId });
  }

  private ids(type: string, field: string): Observable<string> {
    return this.channel.messages.pipe(
      map((data) => idOf(type, field, data)),
      filter((id) => id !== null),
    );
  }

  private event(type: string): Observable<void> {
    return this.channel.messages.pipe(
      filter((data) => fieldsOf(data)['type'] === type),
      map(() => undefined),
    );
  }
}
