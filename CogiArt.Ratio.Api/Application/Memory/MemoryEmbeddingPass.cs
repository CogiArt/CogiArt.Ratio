// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// One run of the background job: computes at most one batch of missing vectors. A vector is missing when the item has none, one
/// of another model or one of another text. A failed item is counted and stays missing, so a later run repeats it, after the others.
/// The run stops once the model is unavailable.
/// </summary>
/// <param name="store">The stored vectors</param>
/// <param name="model">The embedding model</param>
/// <param name="failures">The items that failed in this process</param>
/// <param name="logger">Item ids and exception types only</param>
public sealed class MemoryEmbeddingPass(
    IMemoryVectorStore store, IEmbeddingModel model, MemoryEmbeddingFailures failures, ILogger<MemoryEmbeddingPass> logger)
{
    /// <param name="cancellationToken">Ends the run</param>
    public async Task<MemoryEmbeddingPassResult> RunAsync(CancellationToken cancellationToken)
    {
        var modelId = model.ModelId;
        var missing = (await store.SourcesAsync(cancellationToken))
            .Select(source => (Source: source, Text: MemoryEmbeddingText.Of(source)))
            .Where(entry => entry.Source.StoredModelId != modelId || entry.Source.StoredTextHash != MemoryEmbeddingText.Hash(entry.Text))
            .OrderBy(entry => failures.Rank(entry.Source.ItemId))
            .ToList();
        var saved = 0;
        var failed = 0;
        foreach (var (source, text) in missing.Take(MemoryEmbeddingLimits.BatchSize))
        {
            if (!model.IsAvailable)
            {
                break;
            }

            try
            {
                var embedding = await model.EmbedItemAsync(text, cancellationToken);
                await store.SaveAsync(source, modelId, MemoryEmbeddingText.Hash(text), embedding, cancellationToken);
                failures.Succeeded(source.ItemId);
                saved++;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                failures.Failed(source.ItemId);
                failed++;
                logger.LogWarning("No vector for memory item {ItemId}: {ExceptionType}", source.ItemId, exception.GetType().Name);
            }
        }

        return new MemoryEmbeddingPassResult(saved, failed, missing.Count > MemoryEmbeddingLimits.BatchSize);
    }
}
