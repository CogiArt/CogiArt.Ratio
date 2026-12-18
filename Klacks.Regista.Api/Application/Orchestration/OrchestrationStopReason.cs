// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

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
}
