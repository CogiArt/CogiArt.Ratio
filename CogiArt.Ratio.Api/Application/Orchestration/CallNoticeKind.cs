// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// What the owner must know about one writing call of a run: it may have been carried out (check in the app, never retried), it did not
/// run and its confirmation is used up (a new request is needed), it did not run because the app refused it, because the app does not
/// answer, or because Ratio did not send it (the connection or the tool no longer allows it), or the
/// model asked for the same write again and the library refused the repeat.
/// </summary>
public enum CallNoticeKind
{
    OutcomeUnknown = 0,
    NewConfirmationNeeded = 1,
    Refused = 2,
    RepeatedWriteRefused = 3,
    JobNoModel = 4,
    JobModelFailed = 5,
    JobRoundConflict = 6,
    DoneReadInApp = 7,
    JobNotFound = 8,
    JobOrderReleased = 9,
    JobForeignOrder = 10,
    JobInsertedValues = 11,
    JobEmptyText = 12,
    NotReached = 13,
    NotSent = 14,
    SearchUnknown = 15,
    SearchRepeatRefused = 16,
}
