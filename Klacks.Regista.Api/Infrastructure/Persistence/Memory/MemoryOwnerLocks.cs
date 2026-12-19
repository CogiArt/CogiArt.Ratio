// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;

namespace Klacks.Regista.Api.Infrastructure.Persistence.Memory;

/// <summary>
/// One lock per owner (singleton), so the writing memory operations of one owner run one after the other in this process: the
/// read-check-write sequence of a store call can never interleave with another one of the same owner (cap, duplicate, candidate and
/// offer limit checks stay true until saved). Never held across a model call.
/// </summary>
public sealed class MemoryOwnerLocks
{
    private readonly ConcurrentDictionary<int, SemaphoreSlim> _locks = new();

    /// <param name="ownerId">The owner whose writes are serialised</param>
    /// <param name="body">The read-check-write sequence, run while the owner's lock is held</param>
    /// <param name="cancellationToken">Ends the wait for the lock</param>
    public async Task<T> RunAsync<T>(int ownerId, Func<Task<T>> body, CancellationToken cancellationToken)
    {
        var gate = _locks.GetOrAdd(ownerId, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            return await body();
        }
        finally
        {
            gate.Release();
        }
    }
}
