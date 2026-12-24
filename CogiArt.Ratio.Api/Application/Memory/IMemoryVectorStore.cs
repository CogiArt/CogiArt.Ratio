// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The stored vectors of the active memory items. Only called when the vector tables exist (<see cref="MemoryVectorStatus"/>).
/// </summary>
public interface IMemoryVectorStore
{
    /// <returns>Every active item of every owner with what is known about its stored vector</returns>
    Task<IReadOnlyList<MemoryEmbeddingSource>> SourcesAsync(CancellationToken cancellationToken);

    /// <summary>Stores or replaces the vector, unless the item is gone, no longer active or has another text meanwhile.</summary>
    /// <param name="computed">The item as it was embedded</param>
    /// <param name="modelId">The model that computed the vector</param>
    /// <param name="textHash">Hash of the embedded text</param>
    /// <param name="embedding">The vector</param>
    /// <param name="cancellationToken">Ends the statement</param>
    Task SaveAsync(MemoryEmbeddingSource computed, string modelId, string textHash, float[] embedding, CancellationToken cancellationToken);

    /// <returns>The owner's active items closest to the query among the vectors of this model, closest first</returns>
    Task<IReadOnlyList<MemoryVectorHit>> SearchAsync(
        int ownerId, string modelId, float[] query, int limit, CancellationToken cancellationToken);
}
