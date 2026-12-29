// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Reading;

/// <summary>How a weekly reading ended; only a completed one counts for the seven days and moves the point from which is read.</summary>
public enum ReadingOutcome
{
    Running = 0,
    Completed = 1,
    Failed = 2,
    Cancelled = 3,
    Interrupted = 4,
}
