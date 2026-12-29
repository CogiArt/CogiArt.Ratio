// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>How an attempted call ended, as far as Ratio knows. Stored as a number.</summary>
public enum ActionCallOutcome
{
    Done = 0,
    AnsweredWithError = 1,
    NotRun = 2,
    MayHaveRun = 3,
    Waiting = 4,
}
