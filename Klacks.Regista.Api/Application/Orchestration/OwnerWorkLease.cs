// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// Holds the owner's work gate of <see cref="OrchestrationRunStore"/> (one run works at a time per owner) until disposed.
/// </summary>
/// <param name="gate">The owner's gate, already entered</param>
public sealed class OwnerWorkLease(SemaphoreSlim gate) : IDisposable
{
    private int _released;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _released, 1) == 0)
        {
            gate.Release();
        }
    }
}
