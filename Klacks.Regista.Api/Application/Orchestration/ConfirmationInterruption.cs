// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// How a confirmed call ended when the library threw instead of returning a result: not at all (<see cref="None"/>), cancelled by the
/// owner before its request left Regista (it did not run; its confirmation is used up), or any other way, after which it may have run.
/// </summary>
public enum ConfirmationInterruption
{
    None = 0,
    NotSent = 1,
    MayHaveRun = 2,
}
