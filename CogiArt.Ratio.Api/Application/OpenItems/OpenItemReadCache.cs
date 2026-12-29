// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.OpenItems;

namespace CogiArt.Ratio.Api.Application.OpenItems;


/// <summary>
/// The last read of the apps, in memory only (a singleton): opening the page twice within <see cref="OpenItemLimits.MinReadIntervalSeconds"/>
/// asks no app again, two pages at once share one read, and when an app cannot be reached its last entries stay with their time.
/// </summary>
/// <param name="clock">The time source</param>
public sealed class OpenItemReadCache(TimeProvider clock)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private int _ownerId;
    private long _attempted;
    private IReadOnlyList<SourceRead>? _reads;

    /// <param name="ownerId">The owner; another owner's reads are dropped</param>
    /// <param name="read">Asks the apps and notes what they said</param>
    /// <param name="cancellationToken">Ends the wait</param>
    public async Task<IReadOnlyList<SourceRead>> GetAsync(
        int ownerId, Func<Task<IReadOnlyList<SourceRead>>> read, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_ownerId != ownerId)
            {
                _ownerId = ownerId;
                _reads = null;
            }

            if (_reads is null || clock.GetElapsedTime(_attempted) >= TimeSpan.FromSeconds(OpenItemLimits.MinReadIntervalSeconds))
            {
                var fresh = await read();
                _reads = fresh.Select(Kept).ToList();
                _attempted = clock.GetTimestamp();
            }

            return _reads;
        }
        finally
        {
            _gate.Release();
        }
    }

    private SourceRead Kept(SourceRead fresh) =>
        fresh.State == OpenItemReadState.NotReached && Earlier(fresh.Source) is { } earlier ? earlier with { State = fresh.State } : fresh;

    private SourceRead? Earlier(OpenItemSource source) => _reads?.FirstOrDefault(read => read.Source == source);
}
