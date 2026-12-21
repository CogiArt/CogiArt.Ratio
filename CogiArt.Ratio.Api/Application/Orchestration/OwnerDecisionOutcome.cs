// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Run;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// What the owner's decision on one waiting call came to, as the confirmation route hands it to the run.
/// </summary>
/// <param name="Approved">True when the owner approved</param>
/// <param name="Result">The library's result of the confirmed call; null when declined, interrupted or the library's run expired</param>
/// <param name="Interruption">How the confirmed call ended when the library threw instead of returning</param>
public sealed record OwnerDecisionOutcome(bool Approved, McpClientCallResult? Result, ConfirmationInterruption Interruption);
