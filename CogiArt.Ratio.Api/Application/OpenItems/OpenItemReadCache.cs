// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.OpenItems;

namespace CogiArt.Ratio.Api.Application.OpenItems;

/// <summary>
/// The last read of the apps, in memory only (a singleton): opening the page twice within <see cref="OpenItemLimits.MinReadIntervalSeconds"/>
/// asks no app again, two pages at once share one read, and when an app cannot be reached its last entries stay with their time. A read that ends in an exception
/// (Ratio's own database) is not kept, so the next page asks again.
/// </summary>
/// <param name="clock">The time source</param>
public sealed class OpenItemReadCache(TimeProvider clock)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile Held? _held;

    /// <param name="ownerId">The owner; another owner's reads are dropped</param>
    /// <param name="read">Asks the apps and notes what they said</param>
    /// <param name="cancellationToken">Ends the wait</param>
    public async Task<IReadOnlyList<SourceRead>> GetAsync(
        int ownerId, Func<Task<IReadOnlyList<SourceRead>>> read, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var held = _held?.OwnerId == ownerId ? _held : null;
            if (held is null || clock.GetElapsedTime(held.AttemptedAt) >= TimeSpan.FromSeconds(OpenItemLimits.MinReadIntervalSeconds))
            {
                var fresh = await read();
                held = new Held(ownerId, clock.GetTimestamp(), [.. fresh.Select(source => Kept(source, held))]);
                _held = held;
            }

            return held.Reads;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>The last read whatever its age, without waiting for one under way; null when there is none.</summary>
    /// <param name="ownerId">The owner</param>
    public IReadOnlyList<SourceRead>? Last(int ownerId) => _held is { } held && held.OwnerId == ownerId ? held.Reads : null;

    private static SourceRead Kept(SourceRead fresh, Held? before) =>
        fresh.State == OpenItemReadState.NotReached && before?.Reads.FirstOrDefault(read => read.Source == fresh.Source) is { } earlier
            ? earlier with { State = fresh.State }
            : fresh;

    private sealed record Held(int OwnerId, long AttemptedAt, IReadOnlyList<SourceRead> Reads);
}
