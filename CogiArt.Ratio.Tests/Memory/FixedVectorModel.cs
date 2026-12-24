// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// An embedding model with fixed vectors for the selection tests: every text gets the same direction; it notes the questions it was
/// asked, and it can fail or never answer a question.
/// </summary>
internal sealed class FixedVectorModel : IEmbeddingModel
{
    public bool IsAvailable { get; set; } = true;

    public string ModelId => "fixed";

    public bool Fails { get; set; }

    public bool Hangs { get; set; }

    public System.Collections.Concurrent.ConcurrentQueue<string> Queries { get; } = new();

    public async Task<float[]> EmbedQueryAsync(string text, CancellationToken cancellationToken)
    {
        Queries.Enqueue(text);
        if (Fails)
        {
            throw new InvalidOperationException("The fixed model fails.");
        }

        if (Hangs)
        {
            await new TaskCompletionSource().Task;
        }

        return Vector();
    }

    public Task<float[]> EmbedItemAsync(string text, CancellationToken cancellationToken) => Task.FromResult(Vector());

    private static float[] Vector()
    {
        var vector = new float[MemoryEmbeddingLimits.Dimension];
        vector[0] = 1;
        return vector;
    }
}
