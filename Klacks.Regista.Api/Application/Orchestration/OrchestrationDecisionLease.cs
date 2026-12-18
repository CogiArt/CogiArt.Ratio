// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.McpClient.Run;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// The owner's decision on one waiting call in progress: the run's state, the library's run handle of this request (null when the
/// library's run expired) and the owner's work gate, released on dispose. Only the owner's confirmation route gets one.
/// </summary>
/// <param name="state">The run's state</param>
/// <param name="run">The library's run handle, or null</param>
/// <param name="pendingId">The waiting call decided on</param>
/// <param name="lease">The owner's work gate</param>
public sealed class OrchestrationDecisionLease(OrchestrationRunState state, McpClientRun? run, Guid pendingId, OwnerWorkLease lease) : IDisposable
{
    public OrchestrationRunState State { get; } = state;

    public McpClientRun? Run { get; } = run;

    public Guid PendingId { get; } = pendingId;

    public void Dispose() => lease.Dispose();
}
