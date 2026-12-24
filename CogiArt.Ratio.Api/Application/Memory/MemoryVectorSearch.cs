// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The meaning search over the owner's memory. Without the vector tables or without a model it answers no hit, and the caller goes
/// on with keywords. Cut-off and caps belong to the selection (<see cref="MemorySelectionMerge"/>).
/// </summary>
/// <param name="store">The stored vectors</param>
/// <param name="model">The embedding model</param>
/// <param name="status">Whether the vector tables can be used</param>
public sealed class MemoryVectorSearch(IMemoryVectorStore store, IEmbeddingModel model, MemoryVectorStatus status)
{
    /// <param name="ownerId">Whose items are searched</param>
    /// <param name="query">The owner's words</param>
    /// <param name="cancellationToken">Ends the search</param>
    public async Task<IReadOnlyList<MemoryVectorHit>> FindAsync(int ownerId, string query, CancellationToken cancellationToken)
    {
        if (status.State != MemoryVectorState.Ready || !model.IsAvailable || string.IsNullOrWhiteSpace(query))
        {
            return [];
        }

        var embedding = await model.EmbedQueryAsync(query, cancellationToken);
        return await store.SearchAsync(ownerId, model.ModelId, embedding, MemoryEmbeddingLimits.SearchLimit, cancellationToken);
    }
}
