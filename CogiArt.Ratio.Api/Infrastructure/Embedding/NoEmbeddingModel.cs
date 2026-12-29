// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;

namespace CogiArt.Ratio.Api.Infrastructure.Embedding;

/// <summary>
/// No model folder is configured: nothing is computed and the memory works with keywords.
/// </summary>
public sealed class NoEmbeddingModel : IEmbeddingModel
{
    public bool IsAvailable => false;

    public string ModelId => string.Empty;

    public Task<float[]> EmbedQueryAsync(string text, CancellationToken cancellationToken) => throw Missing();

    public Task<float[]> EmbedItemAsync(string text, CancellationToken cancellationToken) => throw Missing();

    private static InvalidOperationException Missing() => new("No embedding model is installed.");
}
