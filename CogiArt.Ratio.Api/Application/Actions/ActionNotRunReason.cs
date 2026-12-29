// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>Why Ratio itself did not ask the library for a call. Stored as a number.</summary>
public enum ActionNotRunReason
{
    UnknownFunction = 0,
    CallBudgetReached = 1,
    ToolNotInCatalogue = 2,
    NeedsOwnerClick = 3,
    SameAsWaitingCall = 4,
    ArgumentsRefused = 5,
}
