// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The vector store in memory, for the tests of the background job and the search that need no database: the sources are the list
/// the test fills, a saved vector is noted on its source.
/// </summary>
internal sealed class FakeMemoryVectorStore : IMemoryVectorStore
{
    public List<MemoryEmbeddingSource> Sources { get; } = [];

    public List<MemoryVectorHit> Hits { get; } = [];

    public List<IReadOnlyList<MemoryVectorHit>> HitsPerSearch { get; } = [];

    public Action? Searched { get; set; }

    public int Searches { get; private set; }

    public Task<IReadOnlyList<MemoryEmbeddingSource>> SourcesAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<MemoryEmbeddingSource>>(Sources.ToList());

    public Task SaveAsync(
        MemoryEmbeddingSource computed, string modelId, string textHash, float[] embedding, CancellationToken cancellationToken)
    {
        var index = Sources.FindIndex(source => source.ItemId == computed.ItemId);
        Sources[index] = Sources[index] with { StoredModelId = modelId, StoredTextHash = textHash };
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<MemoryVectorHit>> SearchAsync(
        int ownerId, string modelId, float[] query, int limit, CancellationToken cancellationToken)
    {
        var hits = Searches < HitsPerSearch.Count ? HitsPerSearch[Searches] : Hits.ToList();
        Searches++;
        Searched?.Invoke();
        return Task.FromResult(hits);
    }
}
