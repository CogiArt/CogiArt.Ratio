// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The meaning searches before a run, one after the other under one time limit. They never hold the answer up: a first search that
/// fails or passes the limit gives no hit and the run goes on with the keywords; a second one that fails, is too late or finds the
/// embedding busy leaves the hits of the first. Only the run's own cancellation gets through. Each search that was started writes one
/// line with its duration, its hit count and the time since the first began; without a line the second one was not started.
/// </summary>
/// <param name="search">The meaning search</param>
/// <param name="clock">The time source of the limit</param>
/// <param name="logger">Exception types, counts and durations only</param>
public sealed class MemoryMeaningRecall(MemoryVectorSearch search, TimeProvider clock, ILogger<MemoryMeaningRecall> logger)
{
    private const int FirstSearch = 1;
    private const int SecondSearch = 2;

    /// <param name="ownerId">Whose items are searched</param>
    /// <param name="ownerMessages">The segments of the owner's messages of the conversation, oldest first</param>
    /// <param name="cancellationToken">The run's cancellation</param>
    public async Task<(IReadOnlyList<MemoryVectorHit> First, IReadOnlyList<MemoryVectorHit> Second)> FindAsync(
        int ownerId, IReadOnlyList<IReadOnlyList<MessageSegment>> ownerMessages, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (newest, withPrevious) = MemoryMeaningQuery.Of(ownerMessages);
        using var limit = new CancellationTokenSource(MemoryMeaningLimits.SearchTimeout, clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        var started = clock.GetTimestamp();
        var first = await SearchAsync(FirstSearch, ownerId, newest, started, linked.Token, cancellationToken);
        var second = first.Count == 0 || withPrevious.Length == 0
            ? []
            : await SearchAsync(SecondSearch, ownerId, withPrevious, started, linked.Token, cancellationToken);
        return (first, second);
    }

    private async Task<IReadOnlyList<MemoryVectorHit>> SearchAsync(
        int number, int ownerId, string query, long started, CancellationToken limited, CancellationToken cancellationToken)
    {
        var began = clock.GetTimestamp();
        try
        {
            var hits = await Task.Run(() => search.FindAsync(ownerId, query, limited), limited).WaitAsync(limited);
            logger.LogInformation("Meaning search {Search}: {ElapsedMs} ms, {Hits} hits, {TotalMs} ms since the first began.",
                number, Milliseconds(began), hits.Count, Milliseconds(started));
            return hits;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "Meaning search {Search} gave no result after {ElapsedMs} ms ({ExceptionType}), {TotalMs} ms since the first began; keywords or the earlier search only.",
                number, Milliseconds(began), exception.GetType().Name, Milliseconds(started));
            return [];
        }
    }

    private long Milliseconds(long since) => (long)clock.GetElapsedTime(since).TotalMilliseconds;
}
