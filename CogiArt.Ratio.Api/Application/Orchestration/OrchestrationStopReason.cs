// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Why a run stopped without an answer (<see cref="None"/> while it runs or after an answer).
/// </summary>
public enum OrchestrationStopReason
{
    None = 0,
    NoModel = 1,
    ModelFailed = 2,
    RoundLimit = 3,
    TimeBudget = 4,
    TokenBudget = 5,
    RunExpired = 6,
    Cancelled = 7,
    /// <summary>Ratio was restarted while the run worked or waited: nothing of it runs, the owner asks again.</summary>
    Interrupted = 8,
    /// <summary>The model is a cloud service and the owner's values to replace are not known now: nothing was sent.</summary>
    OwnValuesUnknown = 9,
}
