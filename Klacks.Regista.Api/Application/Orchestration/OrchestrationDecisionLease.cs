// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.McpClient.Run;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// The owner's decision on one waiting call in progress: the run's state (already working again), the library's run handle of this
/// request (null when the library's run expired) and the owner's work gate. Only the owner's confirmation route gets one. The gate passes
/// to the background work that continues the run (<see cref="HandOver"/>); disposed without that, the run stops and the gate is released,
/// so a failed decision never leaves the run working.
/// </summary>
/// <param name="state">The run's state</param>
/// <param name="run">The library's run handle, or null</param>
/// <param name="pending">The confirmation card of the waiting call decided on</param>
/// <param name="gate">The owner's work gate</param>
public sealed class OrchestrationDecisionLease(
    OrchestrationRunState state, McpClientRun? run, PendingConfirmationView pending, OwnerWorkLease gate) : IDisposable
{
    private int _handedOver;

    public OrchestrationRunState State { get; } = state;

    public McpClientRun? Run { get; } = run;

    public PendingConfirmationView Pending { get; } = pending;

    public Guid PendingId => Pending.Id;

    /// <summary>The gate for the background work; afterwards disposing this lease does nothing.</summary>
    internal OwnerWorkLease HandOver()
    {
        Interlocked.Exchange(ref _handedOver, 1);
        return gate;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _handedOver, 1) == 0)
        {
            State.Stop(OrchestrationStopReason.ModelFailed);
            gate.Dispose();
        }
    }
}
