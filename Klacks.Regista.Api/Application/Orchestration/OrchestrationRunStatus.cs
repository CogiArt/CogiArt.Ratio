// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// Where a run stands: still working, waiting for the owner's decision on one or more tool calls, answered, or stopped (see the stop
/// reason).
/// </summary>
public enum OrchestrationRunStatus
{
    Working = 0,
    AwaitingConfirmation = 1,
    Answered = 2,
    Stopped = 3,
}
