// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The items whose vector could not be computed in this process (singleton). They wait behind all others, the one that failed
/// longest ago first, so items that always fail never keep the rest from their turn.
/// </summary>
public sealed class MemoryEmbeddingFailures
{
    private readonly ConcurrentDictionary<Guid, long> _failed = new();
    private long _count;

    /// <returns>0 for an item that has not failed, else a number that grows with every later failure</returns>
    public long Rank(Guid itemId) => _failed.GetValueOrDefault(itemId);

    public void Failed(Guid itemId) => _failed[itemId] = Interlocked.Increment(ref _count);

    public void Succeeded(Guid itemId) => _failed.TryRemove(itemId, out _);
}
