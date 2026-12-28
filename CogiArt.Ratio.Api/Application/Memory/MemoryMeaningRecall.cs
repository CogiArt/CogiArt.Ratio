// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The meaning searches before a run, one after the other under one time limit. They never hold the answer up: a first search that
/// fails or passes the limit gives no hit and the run goes on with the keywords; a second one that fails, is too late or finds the
/// embedding busy leaves the hits of the first. Only the run's own cancellation gets through.
/// </summary>
/// <param name="search">The meaning search</param>
/// <param name="clock">The time source of the limit</param>
/// <param name="logger">Exception types only</param>
public sealed class MemoryMeaningRecall(MemoryVectorSearch search, TimeProvider clock, ILogger<MemoryMeaningRecall> logger)
{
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
        var first = await SearchAsync(ownerId, newest, linked.Token, cancellationToken);
        var second = first.Count == 0 ? [] : await SearchAsync(ownerId, withPrevious, linked.Token, cancellationToken);
        return (first, second);
    }

    private async Task<IReadOnlyList<MemoryVectorHit>> SearchAsync(
        int ownerId, string query, CancellationToken limited, CancellationToken cancellationToken)
    {
        try
        {
            return await Task.Run(() => search.FindAsync(ownerId, query, limited), limited).WaitAsync(limited);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("The meaning search gave no result ({ExceptionType}); keywords or the earlier search only.", exception.GetType().Name);
            return [];
        }
    }
}
