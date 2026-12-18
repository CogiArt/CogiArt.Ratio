// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// Why a run request was not taken: the message is empty or too long, another run of the owner is working, or the run or waiting call
/// is unknown (expired, another owner's, already decided).
/// </summary>
public enum OrchestrationRefusal
{
    None = 0,
    MessageInvalid = 1,
    Busy = 2,
    NotFound = 3,
}
