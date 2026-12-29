// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>What one look at an owner came to.</summary>
public enum ReadingAttempt
{
    SwitchedOff = 0,
    NotDue = 1,
    Busy = 2,
    NothingToRead = 3,
    NoModel = 4,
    Completed = 5,
    Failed = 6,
    Cancelled = 7,
}
