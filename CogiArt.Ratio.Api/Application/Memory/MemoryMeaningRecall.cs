// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The meaning search before a run. It never holds the answer up: a search that fails or passes the time limit gives no hit, and the
/// run goes on with the keywords. Only the run's own cancellation gets through.
/// </summary>
/// <param name="search">The meaning search</param>
/// <param name="clock">The time source of the limit</param>
/// <param name="logger">Exception types only</param>
public sealed class MemoryMeaningRecall(MemoryVectorSearch search, TimeProvider clock, ILogger<MemoryMeaningRecall> logger)
{
    /// <param name="ownerId">Whose items are searched</param>
    /// <param name="ownerMessages">The segments of the owner's messages of the conversation, oldest first</param>
    /// <param name="cancellationToken">The run's cancellation</param>
    public async Task<IReadOnlyList<MemoryVectorHit>> FindAsync(
        int ownerId, IReadOnlyList<IReadOnlyList<MessageSegment>> ownerMessages, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var query = MemoryMeaningQuery.Of(ownerMessages);
        using var limit = new CancellationTokenSource(MemoryMeaningLimits.SearchTimeout, clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            return await Task.Run(() => search.FindAsync(ownerId, query, linked.Token), linked.Token).WaitAsync(linked.Token);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The meaning search gave no result ({ExceptionType}); keywords only.", exception.GetType().Name);
            return [];
        }
    }
}
