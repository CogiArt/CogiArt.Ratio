// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The meaning search over the owner's memory. Without the vector tables or without a model it answers no hit, and the caller goes
/// on with keywords. Which hits count belongs to the selection (<see cref="MemorySelectionMerge"/>). While an earlier question is still being embedded it answers no hit at once.
/// </summary>
/// <param name="store">The stored vectors</param>
/// <param name="model">The embedding model</param>
/// <param name="status">Whether the vector tables can be used</param>
/// <param name="gate">Lets one question at a time be embedded</param>
public sealed class MemoryVectorSearch(IMemoryVectorStore store, IEmbeddingModel model, MemoryVectorStatus status, MemoryQueryGate gate)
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

        if (!gate.TryEnter())
        {
            return [];
        }

        float[] embedding;
        try
        {
            embedding = await model.EmbedQueryAsync(query, cancellationToken);
        }
        finally
        {
            gate.Leave();
        }

        return await store.SearchAsync(ownerId, model.ModelId, embedding, MemoryEmbeddingLimits.SearchLimit, cancellationToken);
    }
}
